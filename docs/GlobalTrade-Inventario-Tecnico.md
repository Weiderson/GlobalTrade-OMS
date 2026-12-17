# Inventário técnico

**GlobalTrade OMS · Revisão de 16/12/2026 · Código `7e85d3e`**

O GlobalTrade simula câmbio de reais para dólares e compras fracionadas de ativos internacionais. A API confirma o câmbio na mesma requisição. Para compras, reserva o saldo e devolve HTTP 202. O painel acompanha o resultado da execução em segundo plano.

## Arquitetura da aplicação

```mermaid
flowchart TD
  P["Painel React"] -->|HTTP| A["API .NET"]
  A -->|Reserva e outbox| M[("MySQL")]
  M -->|Outbox pendente| W["Worker .NET"]
  W -->|Publicação| R["RabbitMQ"]
  R -->|Execução e auditoria| W
  W -->|Saldo e posição| M
  W -->|Histórico| D[("MongoDB")]
  D -->|Consulta de auditoria| A
  R -->|Preços e status| A
  A -->|SignalR| P
```

### Da compra à auditoria

1. O painel envia símbolo, quantidade e uma chave de idempotência. A API verifica a cotação e o saldo disponível.
2. Uma transação no MySQL reserva os dólares, cria a ordem pendente e grava a mensagem na outbox. A aceitação ainda não confirma a compra.
3. O publicador do Worker encaminha mensagens pendentes ao RabbitMQ. O consumidor usa o identificador da mensagem para impedir que uma reentrega repita a execução.
4. Na execução, o Worker consome a reserva e atualiza a posição. Na rejeição, libera os dólares. Em caso de falha persistente, a fila de execução tem um fluxo de compensação descrito na [auditoria](GlobalTrade-Auditoria.md).
5. A API recebe o evento de status e o retransmite pelo SignalR. Em paralelo, o consumidor de auditoria grava o histórico no MongoDB. Por isso, o status final pode aparecer antes da linha do tempo completa.

## Componentes e versões

| Camada | Tecnologia de referência | Responsabilidade |
| --- | --- | --- |
| Interface | React 19, TypeScript, Vite, Tailwind CSS, Lucide React | Boleta, saldos, cotações e auditoria |
| Tempo real | @microsoft/signalr 10 e ASP.NET Core SignalR | Conexão do painel ao hub da API |
| API | .NET 10 e ASP.NET Core | REST, validação, câmbio e aceitação de ordens |
| Worker | .NET 10 e BackgroundService | Outbox, execução, cotações e auditoria |
| Persistência relacional | MySQL 8.4 e MySql.EntityFrameworkCore 10.0.12 | Saldos, posições, recibos e transações |
| Auditoria | MongoDB 8.0 e MongoDB.Driver 3.14.1 | Eventos de cada ordem |
| Mensageria | RabbitMQ 4 e RabbitMQ.Client 7.3.0 | Transporte dos eventos e filas de falha |
| Resiliência | Microsoft.Extensions.Resilience 10.11.1 e Polly | Timeout, novas tentativas e fallback |
| Entrega | Docker Compose, GitHub Actions e GHCR | Testar, empacotar e distribuir imagens |
| Demonstração | EC2, Caddy e Nginx | Entrada HTTPS e encaminhamento ao painel e à API |

As versões representam a configuração do repositório. Consulte o [projeto de infraestrutura](../src/GlobalTrade.Infrastructure/GlobalTrade.Infrastructure.csproj), o [manifesto do frontend](../frontend/package.json), as [versões resolvidas pelo npm](../frontend/package-lock.json) e o [Compose](../compose.yaml) antes de atualizar dependências.

## Cotações e câmbio

O câmbio usa uma taxa simulada própria. A Finnhub fornece preços de ativos quando a integração está habilitada. O backend consulta o recurso de cotação com o símbolo do ativo e envia a credencial no cabeçalho `X-Finnhub-Token`. Configure as variáveis de ambiente fora do repositório.

| Parâmetro | Comportamento |
| --- | --- |
| `MarketData__UseExternalApi` | Desabilitado por padrão no Compose |
| `MarketData__ApiKey` | Credencial do provedor, restrita ao backend |
| Timeout | 2 segundos por chamada externa |
| Cache | 15 segundos por ativo e por processo, inclusive após fallback |
| Publicação | O Worker publica preços a cada 3 segundos. Uma publicação pode reutilizar o valor em cache. |
| Indicação no painel | Origem, horário e aviso a partir de 60 segundos de atraso quando o horário está disponível |

Se a chave faltar, a chamada falhar ou os dados forem inválidos, o [provedor resiliente](../src/GlobalTrade.Infrastructure/ResilientMarketDataProvider.cs) recorre ao simulador. O painel distingue dados simulados e externos.

## Interfaces e diagnóstico

| Interface | Resultado esperado |
| --- | --- |
| `GET /api/account` | Saldo em BRL e valores em USD disponíveis e reservados |
| `POST /api/exchanges` | Câmbio concluído com atualização atômica |
| `POST /api/orders` | HTTP 202 e localização da ordem aceita |
| `GET /api/orders` e `GET /api/orders/{orderId}` | Histórico e consulta individual |
| `GET /api/orders/{orderId}/audit` | Eventos em ordem cronológica |
| `/hubs/market` | Eventos MarketQuoteUpdated e OrderStatusChanged |
| `/health/live` e `/health` | Resposta do processo e estado das dependências |

Os [contratos](CONTRACTS.md) detalham cabeçalhos, erros, filas e mensagens. A [API de eventos](../src/GlobalTrade.Api/MarketEventRelay.cs) envia as notificações ao painel. O Worker comunica-se com a API pelo RabbitMQ.

## Da revisão à publicação

```mermaid
flowchart TD
  B["Branch de trabalho"] --> P["Pull request e testes"]
  P -->|Merge aprovado| M["Push na main"]
  M --> T["Testes de backend, frontend e Compose"]
  T -->|Sucesso| G["Imagens no GHCR e Compose por digest"]
  G -->|Implantação manual| E["EC2 com Docker Compose"]
  E --> V["Verificar saúde e demonstração"]
```

O [workflow de CI](../.github/workflows/ci.yml) verifica o código candidato. Após o push na main, o trabalho de publicação depende do sucesso dos três grupos de testes. Ele publica as imagens da API, do Worker e do frontend com a identificação do commit e gera o artefato `globaltrade-compose-imagens`. O arquivo `compose.images.yaml` fixa o conteúdo de cada imagem pelo digest SHA-256.

**Publicação e implantação são etapas separadas.** A disponibilidade das imagens no GHCR não comprova qual revisão está em execução na EC2. Para confirmar a versão, compare os digests implantados com o artefato da execução escolhida e valide a saúde e o painel. O [Compose de implantação](../deploy/lightsail/compose.yaml) mantém o nome histórico da pasta Lightsail.

## Execução local e testes

Na raiz do projeto, siga a [preparação do ambiente](../README.md) antes de iniciar o Compose. Execute os testes de integração apenas com uma base dedicada, separada dos dados da demonstração.

```powershell
docker compose up --build --wait
dotnet build
dotnet test tests/GlobalTrade.UnitTests
npm --prefix frontend test
npm --prefix frontend run build
```

O Compose local publica o painel na porta 5173 e a API na 8080 por padrão. Para saber o que foi testado nesta revisão, consulte a [auditoria técnica](GlobalTrade-Auditoria.md).

**Evolução planejada.** Avaliar Kubernetes com Kind em laboratório local. A implantação atual usa Docker Compose.

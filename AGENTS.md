# Projeto: GlobalTrade OMS
Mini-sistema de negociação de ações internacionais e câmbio, projetado para demonstrar domínio em arquitetura distribuída, sistemas financeiros assíncronos, resiliência e mensageria.

## 1. Stack tecnológica obrigatória
* **Back-end:** .NET 10 (C#), ASP.NET Core Web API, Worker Service (BackgroundService), SignalR, Entity Framework Core 10 (MySQL), MongoDB.Driver, RabbitMQ.Client, Microsoft.Extensions.Resilience (Polly v8), xUnit.
* **Front-end:** React 18+, TypeScript, Vite, Tailwind CSS, Lucide React, `@microsoft/signalr`.
* **Infraestrutura:** Docker e Docker Compose orquestrando toda a stack (MySQL, MongoDB, RabbitMQ, API, Worker, frontend).

## 2. Arquitetura da solução
* `/src/GlobalTrade.Domain`: entidades (`Account`, `Position`, `Order`, `OrderAuditLog`), enum `OrderStatus` (Pending, Executed, Rejected), interfaces (`IMarketDataProvider`, repositórios).
* `/src/GlobalTrade.Application`: casos de uso (câmbio BRL→USD, criação de ordem de compra), DTOs e regras de negócio.
* `/src/GlobalTrade.Infrastructure`:
  * MySQL (EF Core) para saldos e posições, com transações ACID.
  * MongoDB para o histórico e a auditoria das ordens (`OrderAuditLog`).
  * RabbitMQ para publicação e consumo de eventos de ordem, com fila de mensagens com falha (DLQ).
  * Provedor de cotações (`IMarketDataProvider`) com Decorator Polly v8: consulta a API externa (`ExternalMarketDataProvider`) com timeout de 2s e faz fallback para o simulador em memória (`SimulatedMarketDataProvider`). Controlado por `MarketData:UseExternalApi` no `appsettings.json`.
* `/src/GlobalTrade.Api`: endpoints REST, Hub SignalR em `/hubs/market`, Swagger, seed inicial automático e healthchecks (`/health`).
* `/src/GlobalTrade.Worker`: consome a fila do RabbitMQ, simula a execução da ordem (delay ~2s), debita o saldo USD, atualiza a posição no MySQL e grava a auditoria no MongoDB. Também publica a atualização de status para a API (ver seção 5). Inclui um `BackgroundService` que gera cotações simuladas a cada 3 segundos.
* `/tests/GlobalTrade.UnitTests`: testes xUnit (cálculo de câmbio, saldo insuficiente, fallback do `IMarketDataProvider`, idempotência do consumidor).
* `/frontend`: SPA React limpa, responsiva, em tema escuro (estilo Home Broker).

## 3. Regras de negócio e UX
1. **Acesso direto (sem login manual):** seed automático no MySQL com a conta "Investidor Demo", com R$ 10.000,00 (BRL) e US$ 500,00 (USD). O front-end abre direto no painel, enviando um header de demonstração validado pela API.
2. **Câmbio instantâneo (BRL → USD):** conversão síncrona e atômica no MySQL, com spread simulado de 0,5%.
3. **Boleta de compra (AAPL, NVDA, MSFT, VOO, AMZN):** suporta ações fracionadas. A API valida o saldo USD, **reserva o valor na criação da ordem** (ver seção 5), cria a ordem como `Pending`, publica no RabbitMQ e retorna `202 Accepted`. O Worker processa e muda para `Executed` (ou `Rejected`, em caso de falha).
4. **Tempo real (SignalR):** preços e status das ordens atualizam na tela sem F5, com selo "Modo Simulado" ou "Tempo Real".
5. **Auditoria NoSQL:** clicar em uma ordem abre um modal com a linha do tempo lida do MongoDB.

## 4. Contratos (primeira tarefa cria, as demais seguem)
* Crie `/docs/CONTRACTS.md` com: endpoints REST (método, rota, corpo, resposta e códigos de erro), nomes e payloads dos eventos SignalR, nomes das filas e exchanges do RabbitMQ e formato da mensagem de ordem.
* Cada tarefa que alterar um contrato deve atualizar `/docs/CONTRACTS.md` no mesmo PR.
* Antes de implementar, leia `/docs/CONTRACTS.md` se ele existir.

## 5. Consistência e confiabilidade
* **Reserva de saldo:** o saldo USD é reservado (debitado como "bloqueado") na criação da ordem, dentro de transação no MySQL. Assim duas compras simultâneas não gastam o mesmo saldo. O Worker confirma a execução ou libera o valor se a ordem for rejeitada.
* **Outbox:** a ordem e a mensagem de publicação são gravadas na mesma transação do MySQL (tabela `OutboxMessages`). Um publisher em background envia as mensagens pendentes ao RabbitMQ. Isso evita perder eventos quando o broker cai.
* **Idempotência:** o consumidor do Worker registra o `MessageId` processado (tabela `ProcessedMessages`). Reprocessar a mesma mensagem não debita o saldo duas vezes.
* **Retry e DLQ:** falhas transitórias são reprocessadas com retry exponencial (Polly). Mensagens que falham após N tentativas vão para a Dead Letter Queue.
* **Notificação em tempo real:** o Worker não envia SignalR diretamente. Ele publica o evento de mudança de status em uma fila/tópico do RabbitMQ, e a API consome esse evento e repassa ao Hub `/hubs/market`.

## 6. Configuração e segurança
* Nenhum segredo versionado. Crie um `.env.example` com as variáveis necessárias (connection strings de MySQL, MongoDB e RabbitMQ, `MarketData:UseExternalApi`, porta de cada serviço).
* Portas fixas documentadas no README: API 8080, frontend 5173, MySQL 3306, MongoDB 27017, RabbitMQ 5672 (painel 15672).
* Healthchecks nos containers de infraestrutura e no `docker-compose.yml`, com `depends_on` condicionado a `service_healthy`.

## 7. Convenções de código
* Validação de entrada nos endpoints (FluentValidation ou DataAnnotations) e respostas de erro no formato `ProblemDetails`.
* Logs estruturados (Serilog ou `ILogger` com escopos) com `OrderId` e `MessageId` em cada evento de ordem.
* Dockerfiles multi-stage para `GlobalTrade.Api`, `GlobalTrade.Worker` e `frontend`.

## 8. Diretrizes de execução
* Antes de concluir qualquer tarefa, rode `dotnet build`, `dotnet test` (quando houver testes) e `npm run build` (para o frontend). Não abra PR com build ou testes quebrados.
* Escreva testes unitários junto com cada funcionalidade, não só na última tarefa.
* Não altere arquivos fora do escopo da tarefa, exceto `/docs/CONTRACTS.md` e o README.

## 9. Execução autônoma
* Execute a tarefa sem pedir confirmação. Não encerre com perguntas.
* Se houver ambiguidade, escolha a opção mais simples que atenda ao escopo e registre a decisão em `/docs/DECISIONS.md` (data, tarefa, decisão e motivo).
* Se um teste ou build falhar, corrija e rode novamente, até no máximo 3 tentativas. Se ainda falhar, registre o erro em `/docs/DECISIONS.md` e abra o PR marcado como "WIP" com a descrição do problema.
* Ao concluir, atualize `/docs/CONTRACTS.md` (se houver mudança) e `/docs/DECISIONS.md`, e resuma no PR o que foi feito e o que ficou pendente.

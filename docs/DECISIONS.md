# Decisões

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-06 | Estrutura inicial e CI | Usar uma solução `GlobalTrade.slnx` na raiz e manter os comandos existentes do workflow. | O SDK .NET 10 descobre a solução na raiz. O cache do npm usa o lockfile versionado em `frontend/`. |
| 2026-12-06 | Estrutura inicial e CI | Manter Node 20 com Vite 6 nesta etapa. | Preserva a versão de Node configurada no runner. |
| 2026-12-06 | Cálculo de câmbio | Expressar a taxa em USD por BRL e arredondar apenas o valor final em USD para centavos, com pontos médios para longe de zero. | Define uma convenção reproduzível para o cálculo com spread de 0,5%. |
| 2026-12-06 | Contratos iniciais | Usar `X-Demo-Account: demo`, eventos SignalR em PascalCase e mensagens JSON com UUID por evento. | Define um protocolo explícito para o frontend, a API e o Worker antes da integração. |

Pendências da próxima etapa estão em [Contratos](CONTRACTS.md). Incluem os adaptadores de Infrastructure, Dockerfiles multi-stage, Compose e testes dos fluxos ainda não implementados.

A validação foi executada em Linux com .NET 10.0.100, Node 20.20.2 e npm 10.9.11. O primeiro restore paralelo saiu com código 1 porque o ambiente bloqueia os sockets Unix usados pelos processos do MSBuild. O restore e o build passaram após limitar o MSBuild a um processo e desativar a compilação compartilhada no build local. Os seis testes xUnit e o build do frontend passaram. A API respondeu com HTTP 200 em `/health`, no Swagger e na negociação do Hub. O Worker iniciou. A validação local usa as mesmas etapas do CI, com os ajustes de execução do MSBuild restritos ao ambiente de desenvolvimento.

## Conta demo e câmbio

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-06 | Conta demo e câmbio | Usar MySQL com EF Core 10, migração com seed e taxa simulada fixa de 0,20 USD por BRL. | Reproduz a conta inicial e o cálculo de câmbio independentemente de um serviço externo. |
| 2026-12-06 | Consistência do saldo | Condicionar o débito e o crédito ao saldo disponível em uma única atualização MySQL. | O banco coordena conversões concorrentes e só autoriza uma escrita se ambos os saldos admitirem a operação. |
| 2026-12-06 | Integração contínua | Executar os testes HTTP de conta e câmbio contra um serviço MySQL separado no job de backend. | Verifica operações concorrentes com a semântica real do banco de dados. |

No Linux, passaram o restore, o build e 14 testes (12 unitários e 2 de integração) com MySQL 8.4.7. O frontend compilou com Node 20 e npm 10. No teste pelo proxy do Vite com um banco novo, a conta iniciou com R$ 10.000 e US$ 500. A conversão de R$ 1.000 creditou US$ 199 e deixou os saldos em R$ 9.000 e US$ 699.

## Ordens de compra

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-06 | Compra fracionada | Usar preços simulados fixos, seis casas para quantidade e reserva arredondada a centavos. | Mantém a execução reproduzível e a reserva igual ao valor consumido ou devolvido. |
| 2026-12-06 | Mensageria e posição | Usar outbox com confirmação de publicação e gravar a execução, a posição, o marcador da mensagem e o evento de status na mesma transação. | Permite que o RabbitMQ entregue a mesma mensagem novamente sem duplicar o débito ou a posição. |
| 2026-12-06 | Painel | Atualizar as ordens por consulta manual nesta etapa. | Permite verificar o fluxo completo enquanto a entrega por SignalR está pendente. |

A auditoria MongoDB, o consumo dos eventos de status pela API e as cotações em tempo real continuam pendentes.

O build .NET, os 18 testes (14 unitários e 4 de integração) e o build do frontend passaram. No teste com MySQL 8.4.7 e RabbitMQ 4.0.5, uma compra de 0,75 AAPL foi executada com reserva de US$ 150. O mesmo evento foi entregue novamente sem alterar o saldo ou a posição. Uma mensagem JSON inválida foi encaminhada à DLQ.

## Painel em tempo real e auditoria

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-06 | Atualização do painel | Consumir status do RabbitMQ na API e encaminhá-lo ao grupo demo do SignalR. Reconsultar o estado por REST no evento e na reconexão. | O painel recupera eventos que passaram durante desconexões e usa os saldos e ordens persistidos. |
| 2026-12-06 | Cotações simuladas | Publicar cotações a cada três segundos em uma fila limitada com expiração. | Entrega snapshots recentes sem acumular cotações antigas em uma interrupção. |
| 2026-12-06 | Auditoria | Consumir os eventos de ordem no Worker em uma fila durável separada. Usar o MessageId como chave no MongoDB. | Permite retomar a gravação da linha do tempo e ignorar reentregas sem repetir a execução financeira. Eventos anteriores à auditoria são enviados apenas à fila de auditoria. |

O provedor externo de cotações e a orquestração completa por Docker Compose continuam pendentes.

Passaram o build .NET, 21 testes (14 unitários e 7 de integração) e o build do frontend. No teste de ponta a ponta com MySQL 8.4.7, MongoDB 7.0.26 e RabbitMQ 4.0.5, a cotação e o novo status chegaram pelo WebSocket do Vite. Uma ordem criada antes da migração recuperou os dois registros de auditoria sem repetir sua execução.

## Docker Compose e cotações externas

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-06 | Execução local | Criar imagens multi-stage para API, Worker e frontend. Usar Nginx como proxy de mesma origem e aguardar os serviços saudáveis antes do startup. | A stack usa um comando e mantém os endpoints REST e SignalR sob a mesma origem. |
| 2026-12-06 | Cotações externas | Usar a Finnhub com token em cabeçalho e timeout Polly de dois segundos. Manter o simulador como padrão e como fallback. | A demo funciona sem credenciais, inclusive diante de cotações incompletas ou de indisponibilidade externa. |
| 2026-12-06 | Limite de requisições | Reutilizar a cotação por ativo e por processo por 15 segundos. | Permite publicar no painel a cada três segundos sem consultar o provedor externo a cada atualização visual. |

Passaram o restore, os builds, o publish da API e do Worker em Release e os 31 testes (24 unitários e 7 de integração). Os testes do provedor usam respostas HTTP controladas, sem uma credencial externa. A configuração do Compose validou os seis serviços. O roteiro do job Compose passou com processos locais, incluindo Nginx, upgrade WebSocket, execução de ordem, saldo e auditoria. A execução dos contêineres fica para o GitHub Actions, pois o workspace não permite acesso ao socket do Docker.

## Página Sobre e autoria

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-09 | Apresentação do projeto | Adicionar rodapé compartilhado e página React em /sobre com o fluxo de uma ordem, foto local e perfis profissionais do autor. | O fallback de navegação do Vite e do Nginx permite compartilhar o endereço e abrir a página diretamente, sem dependência de roteamento adicional. |
| 2026-12-09 | Origem das cotações na página Sobre | Explicar que a Finnhub é opcional e que o painel identifica a origem de cada cotação. | A atualização automática do painel é a mesma para preços simulados e externos. |

A checagem TypeScript e o build programático do Vite passaram. O teste em navegador conferiu o acesso direto, o recarregamento, os links de navegação, a foto e a largura em telas pequenas. O restore do .NET encontrou uma restrição de acesso ao NuGet.Config do perfil nesta sessão.

## Revisão de idioma e correções da auditoria

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-09 | Revisão de idioma | Manter nomes de funções e métodos em inglês e mensagens da aplicação em português brasileiro. | Preserva a convenção do código e apresenta a validação no idioma do painel. |
| 2026-12-09 | Recebimento de operações | Aceitar `Idempotency-Key` opcional e gravar o resultado aceito junto com a atualização financeira. | Preserva os clientes existentes e permite recuperar uma resposta perdida sem repetir a operação. |
| 2026-12-09 | Fila de falhas | Rejeitar a ordem pendente identificada pela outbox e devolver a reserva em uma transação. Encaminhar mensagens sem vínculo para quarentena. | Permite recuperar o saldo sem confiar no corpo potencialmente corrompido da mensagem. |
| 2026-12-09 | Prontidão | Reportar degradação na API quando MongoDB ou RabbitMQ falham. Exigir as dependências configuradas no Worker. | Preserva os fluxos disponíveis na API e indica dependências de processamento indisponíveis. |
| 2026-12-09 | Painel | Cancelar consultas de saldo substituídas e marcar cotações a partir de 60 segundos de idade. | Evita aplicar respostas fora de ordem e dá contexto ao preço fora do pregão. |

O build .NET passou sem avisos, o build do frontend terminou com êxito e passaram os 35 testes .NET (24 unitários e 11 de integração). A primeira execução de integração no Windows encontrou uma restrição no log de eventos. A repetição usou os demais provedores de log e bancos de teste isolados. No Compose separado da demonstração, a API e o Worker responderam aos checks de prontidão. Foram confirmados a repetição de compra e câmbio, a execução normal e o retorno da reserva com auditoria após duas entregas da mesma mensagem na DLQ. O teste no navegador confirmou o descarte de saldo atrasado, a reutilização da chave de câmbio, a indicação de cotação antiga e a mensagem de formulário em português com o navegador em inglês.

## Manual de integração contínua

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-09 | Documentar o fluxo de PRs | Registrar no manual o uso de uma branch temporária por mudança com o CI existente antes do merge na `main`. | O fluxo atual já verifica os PRs. Uma implantação temporária atende à necessidade adicional de testar o painel manualmente. |

## Marca e perfis do autor

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-09 | Padronizar o nome | Usar GlobalTrade-OMS na interface e na documentação. Usar caminhos relativos nas referências locais dos HTMLs. | Os documentos podem ser abertos a partir de outros clones do repositório. |
| 2026-12-09 | Links da página Sobre | Abrir GitHub e LinkedIn em nova aba e anunciar esse comportamento aos leitores de tela. | Os perfis podem ser consultados com o painel disponível na aba de origem. |

## Proposta de hospedagem gerenciada

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-09 | Documentar a arquitetura na AWS | Registrar no manual local a proposta com ECS Fargate, Application Load Balancer, RDS para MySQL, Amazon MQ para RabbitMQ e MongoDB Atlas. | A proposta reaproveita os contêineres e preserva os contratos de dados e mensageria do projeto. |
| 2026-12-09 | Documentação local da AWS | Guardar as orientações de contratação e cobrança em `docs/aws/plano` e ignorar toda a árvore `docs/aws` no Git. | Mantém esse material no workspace local. |
| 2026-12-09 | Demonstração temporária no Lightsail | Usar um arquivo Compose complementar com Caddy, HTTPS e autenticação de acesso à demonstração. | Reaproveita o painel e o proxy do SignalR e mantém os serviços atrás de uma única entrada HTTPS. |

A validação local confirmou que o Compose publica apenas as portas do Caddy. O teste usou um certificado local confiado pelo cliente e verificou o redirecionamento para HTTPS, a exigência de credenciais, o upgrade WebSocket do SignalR e a execução de uma ordem até a auditoria. Os builds e os 35 testes .NET passaram.

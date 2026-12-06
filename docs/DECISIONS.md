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

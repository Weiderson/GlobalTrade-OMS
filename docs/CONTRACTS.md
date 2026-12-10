# Contratos do GlobalTrade-OMS

## Interface disponível

| Método e rota | Cabeçalhos e corpo da requisição | Resposta |
| --- | --- | --- |
| `GET /health` | Sem cabeçalho específico e sem corpo | `200 application/json` com `{ status, dependencies }` quando o MySQL responde. O status agregado é `Healthy` ou `Degraded`. `503` com `Unhealthy` quando o MySQL falha. |
| `GET /health/live` | Sem cabeçalho específico e sem corpo | `200 text/plain` com `Healthy` quando o processo responde ao HTTP. |
| `GET /swagger/index.html` | Sem cabeçalho específico e sem corpo | `200 text/html` com Swagger UI. |
| `GET /swagger/v1/swagger.json` | Sem cabeçalho específico e sem corpo | `200 application/json` com o documento OpenAPI da API. |

O Hub SignalR está disponível em `/hubs/market?demoAccount=demo`. A negociação e os transportes exigem exatamente um parâmetro `demoAccount=demo`; ausência, repetição ou outro valor retorna `401`. A API associa a conexão ao grupo da conta demo. O parâmetro serve à identificação da conta de demonstração.

Na API, `dependencies` informa os estados de `mysql` e, quando configurados, `mongodb` e `rabbitmq`. Falhas do MongoDB ou do RabbitMQ retornam `Degraded` e preservam os fluxos que dependem apenas do MySQL. No Worker, `/health` devolve `200 text/plain` com `Healthy` após o início do processamento e enquanto as dependências configuradas respondem, ou `503` com `Unhealthy`. O Compose verifica a prontidão do Worker pelo loopback interno na porta 8081. O Worker também expõe `/health/live`.

Na configuração do Lightsail, o proxy HTTPS exige autenticação Basic para servir o painel e encaminhar as requisições a `/api` e `/hubs`. Uma requisição sem credencial válida recebe `401` do proxy. A API e o Hub continuam validando a identificação da conta demo nos formatos descritos abaixo.

## REST de negócio

A conta demo, o câmbio, as ordens de compra e a consulta de auditoria estão disponíveis. O corpo usa JSON com propriedades em camelCase. UUIDs são strings, datas usam ISO 8601 em UTC e decimais são números JSON. Os valores permitidos de `status` são `Pending`, `Executed` e `Rejected`.

Envie `X-Demo-Account: demo` em todas as rotas abaixo. A API deve aceitar exatamente um valor `demo` e resolver a conta sem aceitar um identificador arbitrário do cliente. Cabeçalho ausente, repetido ou inválido retorna `401`. A migração inicial do MySQL cria a conta Investidor Demo com BRL 10000, USD 500 disponíveis e USD 0 reservados. O cabeçalho identifica a conta de demonstração.

| Método e rota | Corpo | Sucesso | Erros específicos |
| --- | --- | --- | --- |
| `GET /api/account` | Sem corpo | `200` com `AccountResponse` | `404` se a conta ainda não existir |
| `POST /api/exchanges` | `{"amountBrl":1000.00}` | `200` com `ExchangeResponse` após a transação | `400` para valor inválido, `409` se o saldo BRL for insuficiente ou o crédito exceder a capacidade do saldo USD |
| `POST /api/orders` | `{"symbol":"AAPL","quantity":0.25}` | `202`, cabeçalho `Location: /api/orders/{orderId}` e `OrderResponse` em `Pending` | `400` para ativo, quantidade ou cabeçalho de origem inválidos, `409` para saldo USD insuficiente, `503` se a cotação estiver indisponível |
| `GET /api/orders` | Sem corpo | `200` com lista de `OrderResponse`, do mais recente ao mais antigo | `404` se a conta ainda não existir |
| `GET /api/orders/{orderId}` | Sem corpo | `200` com `OrderResponse` | `400` para UUID inválido, `404` se a ordem não pertencer à conta ou não existir |
| `GET /api/orders/{orderId}/audit` | Sem corpo | `200` com lista de `OrderAuditEntryResponse` em ordem cronológica. Use lista vazia enquanto a auditoria estiver pendente. | `400` para UUID inválido, `404` se a ordem não pertencer à conta ou não existir, `503` se a auditoria estiver indisponível |

Nos POSTs envie também `Content-Type: application/json`. Os erros usam `application/problem+json` com `type`, `title` e `status`. A resposta pode incluir `detail`, `instance` ou `traceId`. Use `400` para corpo inválido, `415` para tipo de mídia incompatível, `503` para indisponibilidade temporária e `500` para falha inesperada. Erros de validação podem incluir `errors` por campo.

Os textos de erro da API são apresentados em português brasileiro. Identifique os erros pelo código HTTP ou pelo campo `type`, pois os títulos e mensagens são voltados à leitura humana.

Nos POSTs de câmbio e ordem, envie opcionalmente um único `Idempotency-Key` com UUID no formato `xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`. Cabeçalho vazio, UUID zerado, formato incorreto ou repetição do cabeçalho retorna `400`. A chave é vinculada à conta e à operação. Uma repetição com os mesmos dados devolve o status, corpo e, na ordem, o `Location` da aceitação original, mesmo após a execução da ordem. Reutilizar a chave com outros dados válidos retorna `409`. A API grava apenas os resultados bem-sucedidos, na mesma transação do débito ou da criação da ordem e sua outbox. Requisições sem chave mantêm o comportamento original. O painel reutiliza a chave após uma resposta inconclusiva, inclusive após recarregar na mesma sessão.

O painel envia `X-Order-Origin: WebPanel` no `POST /api/orders` para declarar a origem do envio. O cabeçalho é opcional e, quando presente, deve ter exatamente um valor `WebPanel`. Valores inválidos ou repetidos retornam `400`. A origem é metadado de auditoria e uma repetição idempotente preserva a origem registrada na aceitação original.

| DTO | Campos |
| --- | --- |
| `AccountResponse` | `id`, `name`, `brlBalance`, `usdAvailable`, `usdReserved` |
| `ExchangeResponse` | `amountBrl`, `usdPerBrl`, `spreadRate`, `amountUsd` |
| `OrderResponse` | `id`, `symbol`, `quantity`, `unitPriceUsd`, `reservedUsd`, `status`, `createdAt` |
| `OrderAuditEntryResponse` | `messageId`, `status`, `occurredAt`, `reason` (string ou null), `origin` (opcional, `WebPanel`) |

O câmbio usa a taxa simulada fixa de 0,20 USD por BRL. O cálculo aplica `amountBrl × usdPerBrl × (1 − 0.005)`, arredondando o resultado final a duas casas decimais com pontos médios para longe de zero. Por exemplo, BRL 1000 à taxa 0,20 resulta em USD 199. O valor solicitado deve ser positivo, ter no máximo duas casas decimais, caber no saldo de até 9.999.999.999.999.999,99 BRL e render pelo menos USD 0,01. As ordens aceitam apenas compras de quantidade positiva com até seis casas decimais para AAPL, NVDA, MSFT, VOO e AMZN. O backend usa a cotação selecionada pelo provedor de mercado e arredonda a reserva a centavos de dólar com pontos médios para longe de zero. Uma ordem deve reservar pelo menos USD 0,01. A cotação aplicada fica registrada na ordem.

Na conta demo, quando uma conversão válida deixa o saldo em reais abaixo de R$ 1.000,00, o saldo é reposto para R$ 10.000,00 na mesma atualização que credita os dólares. Com exatamente R$ 1.000,00, a reposição ainda não é acionada. O valor solicitado precisa caber no saldo disponível antes da conversão. Na inicialização, a API aplica a mesma reposição se uma conta existente já estiver abaixo do limite. A reposição só altera o saldo em reais e preserva ordens, posições e auditoria.

## SignalR

Eventos servidor → cliente em `/hubs/market`:

| Nome do evento | Payload |
| --- | --- |
| `MarketQuoteUpdated` | `{ symbol, priceUsd, quotedAt, isSimulated }` |
| `OrderStatusChanged` | `{ messageId, orderId, status, occurredAt, reason }` |

`isSimulated` é booleano e controla a indicação “Modo simulado” ou “Tempo real”. O Worker publica as cotações disponíveis a cada 3 segundos, com a origem e o horário da cotação. Ao conectar ou reconectar, o painel consulta as ordens e o saldo por REST. Uma notificação de status também dispara essa consulta, pois as notificações podem ser duplicadas ou perdidas durante uma desconexão.

Por padrão, as cotações são simuladas. Com `MarketData:UseExternalApi=true`, a API e o Worker consultam a Finnhub com timeout de 2 segundos por consulta. Falha HTTP, resposta inválida, falta de token ou timeout acionam o simulador. O cancelamento solicitado pelo chamador é propagado. Cada processo reutiliza por 15 segundos a cotação externa ou o resultado do fallback obtido por ativo.

O painel mostra `quotedAt` no horário local do navegador. Ao completar 60 segundos de idade, o preço aparece como “Cotação desatualizada”. Uma cotação externa recebe o rótulo “Tempo real” enquanto a atualização automática está conectada e o preço tem menos de 60 segundos.

## RabbitMQ

O Worker declara exchanges duráveis do tipo `direct` e filas duráveis, com mensagens JSON persistentes:

| Exchange | Chave de roteamento | Fila | Consumidor |
| --- | --- | --- | --- |
| `globaltrade.orders` | `order.created` | `globaltrade.orders.execute` | Worker |
| `globaltrade.orders` | `order.status.changed` | `globaltrade.orders.status` | API |
| `globaltrade.orders` | `order.created` e `order.status.changed` | `globaltrade.orders.audit` | Worker |
| `globaltrade.market` | `market.quote.updated` | `globaltrade.market.quotes` | API |
| `globaltrade.orders.dlx` | `order.execution.failed` | `globaltrade.orders.execute.dlq` | Worker |
| Exchange padrão | `globaltrade.orders.execute.quarantine` | `globaltrade.orders.execute.quarantine` | Operação |
| `globaltrade.orders.dlx` | `order.status.failed` | `globaltrade.orders.status.dlq` | Operação |
| `globaltrade.orders.dlx` | `order.audit.failed` | `globaltrade.orders.audit.dlq` | Operação |

- `order.created` — `{ messageId, orderId, accountId, symbol, quantity, unitPriceUsd, reservedUsd, occurredAt, origin? }`.
- `order.status.changed` — `{ messageId, orderId, accountId, status, occurredAt, reason, origin? }`. A API usa `accountId` para encaminhar ao grupo da conta. O payload do Hub omite `accountId` e `origin`.

O campo opcional `origin` carrega `WebPanel` quando a origem foi declarada na criação da ordem. O Worker preserva esse valor nos eventos finais, inclusive na compensação pela DLQ, e grava o campo na auditoria do MongoDB quando presente. A auditoria de ordens anteriores continua sem origem declarada. Ao implantar a mudança, atualize a API antes do Worker para que a leitura aceite o campo novo.

`market.quote.updated` carrega o mesmo payload de `MarketQuoteUpdated`. Essas mensagens são descartáveis e expiram em 10 segundos. A fila retém até 100 cotações.

Para eventos de ordem, o identificador AMQP `MessageId` deve repetir o UUID do campo JSON `messageId`. Mantenha o UUID em novas tentativas de publicação ou entrega da mesma mensagem. Atribua um UUID próprio ao evento de mudança de status.

## Consistência e processamento

- Uma atualização atômica no MySQL verifica o saldo e, em caso de sucesso, debita BRL e credita USD na mesma instrução. Na criação da ordem, reserve USD com atualização que verifique o saldo ainda disponível. Crie a ordem `Pending` e grave seu evento em `OutboxMessages` na mesma transação. A API pode retornar `202` após o commit.
- O publicador da outbox só marca uma mensagem como enviada após confirmação do RabbitMQ. A entrega pode ocorrer mais de uma vez. Aplique restrição de unicidade em `ProcessedMessages.MessageId` e grave o marcador na mesma transação MySQL que muda a ordem e o saldo. Na execução, consuma a reserva e atualize a posição. Na rejeição definitiva, devolva a reserva ao saldo disponível.
- O Worker grava `Pending` e o status final no MongoDB com o `MessageId` como chave idempotente. Confirma a entrega da fila de auditoria após gravar o documento. A outbox e a fila durável mantêm o trabalho de auditoria separado da execução financeira. A gravação pode chegar após a atualização no painel. Ao migrar dados antigos, o Worker encaminha eventos de outbox já publicados apenas à fila de auditoria, com confirmação e marcação de envio em `AuditPublishedAt`. Esses eventos não voltam à fila de execução.
- O Worker publica a mudança de status por meio do RabbitMQ. A API consome e encaminha ao Hub. Grave o evento de status na outbox de forma atômica com a transição para impedir perda da notificação.
- Use retry exponencial com Polly para falhas transitórias, com até três novas tentativas por mensagem antes da DLQ da fila de origem. Um erro de negócio definitivo encerra a ordem como `Rejected`. Na DLQ de execução, o Worker busca o evento original da outbox pelo `MessageId` AMQP. Para uma ordem pendente, a rejeição, a liberação da reserva, o marcador idempotente e o novo evento de auditoria são gravados juntos. Ordens finalizadas mantêm o resultado. Uma entrega sem evento correspondente vai para a quarentena. Falhas de compensação deixam a mensagem na fila, com registro em log.

Ordens, posições, outbox e registro de mensagens processadas são persistidos no MySQL. O Worker publica a outbox, executa as ordens simuladas e publica a mudança de status. Uma posição fora do limite de precisão causa rejeição com devolução da reserva. O Compose inicia a stack completa para desenvolvimento local. O relay SignalR usa uma única instância da API. Uma implantação com várias instâncias deve distribuir as mensagens SignalR entre elas.

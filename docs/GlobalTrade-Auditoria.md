# Auditoria técnica

**GlobalTrade OMS · Revisão de 16/12/2026 · Código `7e85d3e`**

As cinco correções propostas em 09/12 têm implementação no código atual. A revisão encontrou controles para proteger o saldo, evitar operações duplicadas e informar quando os dados do painel podem estar desatualizados. A tabela distingue o que foi verificado no código do que ainda requer execução.

## Resultado da revisão

| Prioridade original | Risco observado | Controle atual | Validação específica pendente |
| --- | --- | --- | --- |
| Alta | Saldo retido em ordem com falha | Compensação da reserva | Integração com MySQL e entrega pela fila |
| Alta | Compra ou câmbio em duplicidade | Recibo por chave de idempotência | Concorrência com MySQL |
| Média | Saldo antigo no painel | Cancelamento da consulta anterior | Respostas fora de ordem no navegador |
| Média | Falha parcial invisível | Saúde por dependência | Indisponibilidade controlada |
| Média | Preço antigo com aparência de atual | Horário e aviso de atraso | Cotação controlada no navegador |

## 01 · Recuperação do saldo reservado

**Risco.** Quando uma mensagem esgotava as tentativas de execução e seguia para a fila de falhas (DLQ), a ordem podia continuar pendente com dólares bloqueados.

**Correção implementada.** O [Worker](../src/GlobalTrade.Worker/OrderWorker.cs) procura o evento original pelo identificador da mensagem. Para uma ordem pendente, o MySQL registra juntos a rejeição, a devolução da reserva, o marcador de processamento e o evento de auditoria. Uma ordem finalizada conserva seu resultado.

**Limite.** Uma mensagem sem evento correspondente vai para quarentena. Se a compensação falhar, a mensagem permanece na fila. A recuperação automática descrita aqui vale para a fila de execução.

**Como validar.** Em uma base de testes, repetir a recuperação da mesma ordem. Conferir uma única rejeição, reserva zerada para essa ordem e uma única devolução. O teste `RepeatedDeadLetterRecoveryReleasesTheReservationAndRecordsOneRejection` está em [BuyOrderTests.cs](../tests/GlobalTrade.IntegrationTests/BuyOrderTests.cs). Separadamente, verificar a entrega pelo broker e a leitura posterior da auditoria.

## 02 · Reenvio de uma compra ou conversão

**Risco.** O servidor pode concluir uma operação e a resposta se perder. Ao reenviar o pedido, o cliente poderia repetir o débito.

**Correção implementada.** O [painel de ordens](../frontend/src/OrderPanel.tsx) e a [tela de câmbio](../frontend/src/main.tsx) enviam `Idempotency-Key`. A API vincula a chave à conta e à operação. Com a mesma chave e os mesmos dados, ela devolve a resposta original. Dados válidos diferentes com a mesma chave resultam em HTTP 409.

**Limite.** A chave é opcional. Um cliente que a omite ou gera outra para cada tentativa perde essa proteção. O controle de mensagens duplicadas no Worker atua em outra etapa.

**Como validar.** Executar `ConcurrentRequestsWithTheSameKeyApplyEachOperationOnlyOnce` em [RequestReceiptTests.cs](../tests/GlobalTrade.IntegrationTests/RequestReceiptTests.cs). Conferir também que uma chave reaproveitada com outro valor gera conflito sem novo débito.

## 03 · Saldo após respostas fora de ordem

**Risco.** Na reprodução original, uma consulta antiga terminou depois do câmbio. O painel passou de US$ 519,90 para US$ 500,00 sem nova operação.

**Correção implementada.** O [componente principal](../frontend/src/main.tsx) usa `AbortController` para cancelar a consulta anterior ao iniciar outra atualização ou uma conversão.

**Como validar.** Em um navegador de teste, atrasar a primeira resposta de saldo, concluir o câmbio e liberar a resposta antiga. O saldo exibido deve continuar igual ao saldo confirmado após a conversão. Repetir após atualizar a página.

## 04 · Saúde da API e do Worker

**Risco.** Testar apenas o MySQL podia ocultar falhas de mensageria e auditoria.

**Correção implementada.** A [API](../src/GlobalTrade.Api/Program.cs) separa a resposta do processo em `/health/live` do estado das dependências em `/health`. Com o MySQL disponível, falhas de MongoDB ou RabbitMQ configurados podem resultar em HTTP 200 com estado `Degraded`. Se o MySQL falhar, a API responde 503. O [Worker](../src/GlobalTrade.Worker/Program.cs) verifica MySQL, RabbitMQ e o consumidor de ordens.

**Como validar.** Executar `HealthReportsPartialOutagesWithoutFailingLiveness` em [MarketEndpointsTests.cs](../tests/GlobalTrade.IntegrationTests/MarketEndpointsTests.cs). Em ambiente isolado, conferir também a saúde do Worker no Compose durante falha e recuperação do broker. Ler o campo de estado da API mesmo quando o HTTP for 200.

## 05 · Idade das cotações

**Risco.** Um preço externo podia parecer recente mesmo sem novas atualizações.

**Correção implementada.** A [boleta](../frontend/src/OrderPanel.tsx) informa o horário do preço. Quando há horário disponível e a idade chega a 60 segundos, exibe “Cotação desatualizada”. O selo “Tempo real” exige fonte externa, conexão ativa e ausência de atraso detectado.

**Como validar.** Fornecer preços externos controlados com 59 e 61 segundos de idade. Conferir a transição do aviso e enviar uma cotação recente para verificar que o alerta desaparece.

## Escopo e evidências

**Inspeção original · 09/12/2026.** A revisão `78c29bb`, com alterações locais, registrou cinco ordens executadas, auditorias com estados pendente e executada, cotações simuladas pelo WebSocket e a reprodução da regressão de saldo. A inspeção usou dados existentes e respostas controladas.

**Revisão atual · 16/12/2026.** A comparação abrange código, [contratos](CONTRACTS.md), [Compose](../compose.yaml) e testes disponíveis. Os builds do backend e do frontend passaram, assim como 24 testes unitários .NET e 16 testes do frontend. A compilação .NET usou dependências já restauradas. Os testes de integração não foram executados nesta revisão porque `GLOBALTRADE_TEST_MYSQL` não estava configurada. Os cenários de navegador acima são roteiros para nova verificação.

**Limitações da demonstração.** Os visitantes compartilham a conta. O controle de acesso ao site não isola carteiras por usuário. A consulta real à Finnhub e o comportamento da versão implantada na AWS ficaram fora desta revisão.

Consulte também o [inventário técnico](GlobalTrade-Inventario-Tecnico.md) e as [decisões de arquitetura](DECISIONS.md).

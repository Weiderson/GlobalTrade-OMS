# Decisões

| Data | Tarefa | Decisão | Motivo |
| --- | --- | --- | --- |
| 2026-12-06 | Estrutura inicial e CI | Usar uma solução `GlobalTrade.slnx` na raiz e manter os comandos existentes do workflow. | O SDK .NET 10 descobre a solução na raiz. O cache do npm usa o lockfile versionado em `frontend/`. |
| 2026-12-06 | Estrutura inicial e CI | Manter Node 20 com Vite 6 nesta etapa. | Preserva a versão de Node configurada no runner. |
| 2026-12-06 | Cálculo de câmbio | Expressar a taxa em USD por BRL e arredondar apenas o valor final em USD para centavos, com pontos médios para longe de zero. | Define uma convenção reproduzível para o cálculo com spread de 0,5%. |
| 2026-12-06 | Contratos iniciais | Usar `X-Demo-Account: demo`, eventos SignalR em PascalCase e mensagens JSON com UUID por evento. | Define um protocolo explícito para o frontend, a API e o Worker antes da integração. |

Pendências da próxima etapa estão em [Contratos](CONTRACTS.md). Incluem os adaptadores de Infrastructure, Dockerfiles multi-stage, Compose e testes dos fluxos ainda não implementados.

A validação foi executada em Linux com .NET 10.0.100, Node 20.20.2 e npm 10.9.11. O primeiro restore paralelo saiu com código 1 porque o ambiente bloqueia os sockets Unix usados pelos processos do MSBuild. O restore e o build passaram após limitar o MSBuild a um processo e desativar a compilação compartilhada no build local. Os seis testes xUnit e o build do frontend passaram. A API respondeu com HTTP 200 em `/health`, no Swagger e na negociação do Hub. O Worker iniciou. A validação local usa as mesmas etapas do CI, com os ajustes de execução do MSBuild restritos ao ambiente de desenvolvimento.

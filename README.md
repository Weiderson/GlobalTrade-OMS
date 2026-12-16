# GlobalTrade-OMS

Base de um sistema de demonstração para negociação de ativos internacionais e câmbio de BRL para USD. O painel consulta a conta Investidor Demo e realiza câmbio simulado de BRL para USD e envia ordens de compra fracionadas, atualiza status e cotações via SignalR e consulta o histórico no MongoDB. A API cria a tabela e inicializa os saldos na primeira execução com MySQL. Os fluxos de negociação previstos estão em [Contratos](docs/CONTRACTS.md).

## Demonstração online

[Abra a demonstração](https://globaltrade-oms.duckdns.org/) e me envie uma mensagem privada para solicitar o acesso. [Meu perfil no LinkedIn](https://www.linkedin.com/in/weiderson/)

![Painel do GlobalTrade OMS com saldos, cotações, ordens e auditoria da última compra](docs/imagens/globaltrade-painel.png)

*Captura do painel com dados de demonstração.*

## Documentação técnica

| Documento | O que consultar |
| --- | --- |
| [Inventário técnico](docs/GlobalTrade-Inventario-Tecnico.md) | Arquitetura, tecnologias, fluxo de compra e publicação das imagens |
| [Auditoria técnica](docs/GlobalTrade-Auditoria.md) | Riscos identificados, correções implementadas e validações pendentes |
| [Contratos](docs/CONTRACTS.md) | Rotas REST, eventos SignalR e mensagens do RabbitMQ |
| [Decisões de arquitetura](docs/DECISIONS.md) | Histórico das escolhas técnicas e seus motivos |

Para leitura offline, abra os arquivos HTML de mesmo nome na pasta `docs` após clonar o repositório.

## Subir a aplicação completa no Windows

Com o Docker Desktop em execução e usando contêineres Linux, abra o PowerShell na raiz do projeto:

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
docker compose up --build --wait
```

Abra o [painel](http://localhost:5173) ou a [API no Swagger](http://localhost:8080/swagger). O Compose também inicia o Worker, o MySQL, o MongoDB e o RabbitMQ. A API aplica as migrações e cria a conta demo na primeira inicialização.

Para parar os serviços e preservar os dados, use `docker compose down`. Os volumes mantêm as contas, ordens, auditoria e filas entre execuções. Se alguma porta estiver ocupada, altere a porta publicada correspondente no `.env`. Os contêineres continuam usando as portas internas do Compose.

### Habilitar cotações externas

O modo inicial usa preços simulados e funciona sem cadastro externo. Para consultar a [Finnhub](https://finnhub.io/docs/api), edite o `.env` local:

```dotenv
MarketData__UseExternalApi=true
MarketData__ApiKey=seu_token_finnhub
```

Execute `docker compose up -d api worker` para aplicar a configuração. A consulta externa tem limite de dois segundos. Timeout, falha HTTP, cotação inválida ou falta de token ativam o simulador. A API e o Worker reutilizam a última cotação ou resultado do fallback por 15 segundos, separadamente por ativo e por processo. O painel mostra a fonte e o horário do preço e sinaliza cotações com 60 segundos ou mais de idade. Fora do pregão, a última cotação externa pode refletir o fechamento mais recente.

Para execução fora do Compose, configure as mesmas chaves como variáveis do ambiente da API e do Worker ou use `MarketData:UseExternalApi` no `appsettings.json`. Mantenha o token no ambiente local.

## Pré-requisitos para desenvolvimento sem Compose

- Git, SDK .NET 10 e Node.js 20 com npm.
- MySQL 8.4 com InnoDB, RabbitMQ 4 para executar as ordens e MongoDB 7 ou 8 para a auditoria. Use instâncias locais ou Docker.
- Acesso ao NuGet e ao registry do npm para instalar dependências.

## MySQL local

Os comandos abaixo iniciam um MySQL de desenvolvimento via Docker. A porta 3306 é publicada apenas no loopback. As senhas são exemplos para uso local.

```powershell
docker run --name globaltrade-mysql -p 127.0.0.1:3306:3306 -e MYSQL_ROOT_PASSWORD=local-root-only -e MYSQL_DATABASE=globaltrade -e MYSQL_USER=globaltrade -e MYSQL_PASSWORD=local-only -d mysql:8.4
docker logs -f globaltrade-mysql
```

Aguarde a mensagem de que o servidor aceita conexões na porta 3306 e pressione Ctrl+C para sair dos logs. Para reaproveitar um contêiner existente e parado, use `docker start globaltrade-mysql`.

Na sessão PowerShell da API, configure a conexão. As credenciais devem ter permissão para aplicar a migração inicial no banco `globaltrade`.

```powershell
$env:ConnectionStrings__MySql = 'Server=127.0.0.1;Port=3306;Database=globaltrade;User ID=globaltrade;Password=local-only;SslMode=Disabled;AllowPublicKeyRetrieval=true'
```

## Verificação local no PowerShell

Na raiz do clone, execute cada linha e confirme que termina com sucesso antes de avançar.

```powershell
dotnet restore
dotnet build --no-restore
dotnet test tests/GlobalTrade.UnitTests --no-build --verbosity normal

Push-Location frontend
try {
    npm.cmd ci
    if ($LASTEXITCODE -ne 0) { throw 'npm ci falhou' }
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'npm run build falhou' }
} finally {
    Pop-Location
}
```

Os testes de integração falam com um banco isolado. No MySQL local criado acima, configure-o assim:

```powershell
docker exec globaltrade-mysql mysql -u root -plocal-root-only -e "CREATE DATABASE IF NOT EXISTS globaltrade_tests; GRANT ALL ON globaltrade_tests.* TO 'globaltrade'@'%';"
$env:GLOBALTRADE_TEST_MYSQL = 'Server=127.0.0.1;Port=3306;Database=globaltrade_tests;User ID=globaltrade;Password=local-only;SslMode=Disabled;AllowPublicKeyRetrieval=true'
$env:GLOBALTRADE_TEST_MONGO = 'mongodb://127.0.0.1:27017/globaltrade_audit_tests'
dotnet test --no-build --verbosity normal
```

## RabbitMQ local para ordens

Para desenvolvimento com Docker, inicie o broker e publique as portas apenas no loopback.

```powershell
docker run --name globaltrade-rabbitmq -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 -e RABBITMQ_DEFAULT_USER=globaltrade -e RABBITMQ_DEFAULT_PASS=local-only -d rabbitmq:4-management
```

Configure `ConnectionStrings__MySql` com o mesmo banco usado pela API na sessão PowerShell do Worker. Nessa sessão, configure também a conexão ao broker:

```powershell
$env:ConnectionStrings__RabbitMq = 'amqp://globaltrade:local-only@127.0.0.1:5672/'
```

Use a mesma conexão RabbitMQ na sessão PowerShell da API para habilitar o relay SignalR.

## MongoDB local para auditoria

```powershell
docker run --name globaltrade-mongo -p 127.0.0.1:27017:27017 -d mongo:8.0
$env:ConnectionStrings__MongoDb = 'mongodb://127.0.0.1:27017/globaltrade'
```

Configure a mesma conexão MongoDB nas sessões da API e do Worker. O Worker grava a auditoria e a API consulta o histórico. A instância Docker acima serve ao desenvolvimento local.

Inicie primeiro a API para aplicar as migrações e então inicie o Worker. Uma ordem aceita aparece como pendente e o painel acompanha o status automaticamente. Clique em **Histórico** para consultar a linha do tempo.

## Execução local

Em terminais PowerShell separados na raiz do clone:

- API — `dotnet run --project src/GlobalTrade.Api --no-build -- --urls http://localhost:8080`. Acesse [Swagger](http://localhost:8080/swagger) e confira a resposta com `Invoke-WebRequest http://localhost:8080/health`.
- Worker — `dotnet run --project src/GlobalTrade.Worker --no-build`. A prontidão responde em `http://localhost:8081/health`. No Compose, a porta fica interna ao contêiner.
- Frontend — `Set-Location frontend` e `npm.cmd run dev`. Acesse [o painel](http://localhost:5173).

| Serviço | Porta | Disponibilidade nesta etapa |
| --- | ---: | --- |
| API | 8080 | Local, com o comando acima |
| Prontidão do Worker | 8081 | Loopback do processo |
| Frontend | 5173 | Local, com o comando acima |
| MySQL | 3306 | Local, com os comandos acima |
| MongoDB | 27017 | Local, com o comando acima |
| RabbitMQ | 5672 | Local, com o comando acima |
| Painel RabbitMQ | 15672 | Local, com o comando acima |

O arquivo `.env.example` documenta os nomes das variáveis e usa valores de exemplo. As aplicações .NET leem variáveis do ambiente do processo. O Vite encaminha `/api` e `/hubs` para a API local na porta 8080. Em uma implantação com o build estático, sirva o frontend, `/api` e `/hubs` sob a mesma origem e preserve o upgrade WebSocket. No Compose, o Nginx serve o build e encaminha essas rotas à API, incluindo o upgrade WebSocket.

A API informa a situação do MySQL, do MongoDB e do RabbitMQ configurados em `/health`. Use `/health/live` na API ou no Worker para verificar se o processo responde. Quando uma ordem chega à fila de falhas de execução, o Worker rejeita a ordem pendente e devolve a reserva ao saldo. Mensagens sem vínculo com uma ordem ficam em `globaltrade.orders.execute.quarantine` para inspeção no RabbitMQ.

## Demonstração no AWS Lightsail

Use uma VM Linux com Docker Engine e Compose v2. A configuração adicional de [Lightsail](deploy/lightsail/compose.yaml) publica apenas o Caddy nas portas 80 e 443. O Caddy gerencia o certificado HTTPS e protege todo o painel, a API e o Hub com uma credencial de acesso à demonstração. A conta de investimento permanece compartilhada pelos visitantes autorizados.

Na VM, aponte o DNS do domínio para o IP público da instância e permita tráfego nas portas 80 e 443. Crie um `.env` a partir do exemplo e substitua as senhas de MySQL, MongoDB e RabbitMQ por valores próprios. Informe o usuário de acesso em `DEMO_AUTH_USER` e o domínio em `LIGHTSAIL_DOMAIN`, sem protocolo ou caminho. Gere o hash da senha da demonstração interativamente e salve-o em `DEMO_AUTH_PASSWORD_HASH` entre aspas simples.

```bash
docker run --rm -it caddy:2.11.9-alpine caddy hash-password
chmod 600 .env
docker compose -f compose.yaml -f deploy/lightsail/compose.yaml config --quiet
docker compose -f compose.yaml -f deploy/lightsail/compose.yaml up -d --build --wait
```

Preserve os volumes ao atualizar os serviços. Antes de encerrar a VM de teste, exporte os dados que precisar manter.

### Verificação após a publicação

Cadastre `DEMO_ACCESS_USER` e `DEMO_ACCESS_PASSWORD` em **Settings → Secrets and variables → Actions**. Use o usuário e a senha digitados para acessar a demonstração. O hash usado pelo Caddy fica no `.env` da instância.

Quando o workflow estiver na branch padrão, vá a **Actions → Verificar demonstração no Lightsail → Run workflow**. A verificação faz duas consultas HTTPS, ao painel e à rota da conta demo, e pode ser executada após cada publicação. Ela não cria ordens nem altera saldos.

# GlobalTrade OMS

Base de um sistema de demonstração para negociação de ativos internacionais e câmbio de BRL para USD. O painel consulta a conta Investidor Demo e realiza câmbio simulado de BRL para USD e envia ordens de compra fracionadas, atualiza status e cotações via SignalR e consulta o histórico no MongoDB. A API cria a tabela e inicializa os saldos na primeira execução com MySQL. Os fluxos de negociação previstos estão em [Contratos](docs/CONTRACTS.md).

## Pré-requisitos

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
- Worker — `dotnet run --project src/GlobalTrade.Worker --no-build`.
- Frontend — `Set-Location frontend` e `npm.cmd run dev`. Acesse [o painel](http://localhost:5173).

| Serviço | Porta | Disponibilidade nesta etapa |
| --- | ---: | --- |
| API | 8080 | Local, com o comando acima |
| Frontend | 5173 | Local, com o comando acima |
| MySQL | 3306 | Local, com os comandos acima |
| MongoDB | 27017 | Local, com o comando acima |
| RabbitMQ | 5672 | Local, com o comando acima |
| Painel RabbitMQ | 15672 | Local, com o comando acima |

O arquivo `.env.example` documenta os nomes das variáveis e usa valores de exemplo. As aplicações .NET leem variáveis do ambiente do processo. O Vite encaminha `/api` e `/hubs` para a API local na porta 8080. Em uma implantação com o build estático, sirva o frontend, `/api` e `/hubs` sob a mesma origem e preserve o upgrade WebSocket. A configuração de Docker Compose para a stack completa será entregue junto às integrações.

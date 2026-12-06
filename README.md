# GlobalTrade OMS

Base de um sistema de demonstração para negociação de ativos internacionais e câmbio de BRL para USD. Esta etapa entrega a solução .NET 10, a API inicial, o host do Worker, o cálculo isolado de câmbio com testes e a SPA inicial. Os fluxos de negociação e as integrações previstas estão em [Contratos](docs/CONTRACTS.md).

## Pré-requisitos

- Git, SDK .NET 10 e Node.js 20 com npm.
- Acesso ao NuGet e ao registry do npm para instalar dependências.

## Verificação local no PowerShell

Na raiz do clone, execute cada linha e confirme que termina com sucesso antes de avançar.

```powershell
dotnet restore
dotnet build --no-restore
dotnet test --no-build --verbosity normal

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

## Execução local

Em terminais PowerShell separados na raiz do clone:

- API — `dotnet run --project src/GlobalTrade.Api --no-build -- --urls http://localhost:8080`. Acesse [Swagger](http://localhost:8080/swagger) e confira a resposta com `Invoke-WebRequest http://localhost:8080/health`.
- Worker — `dotnet run --project src/GlobalTrade.Worker --no-build`.
- Frontend — `Set-Location frontend` e `npm.cmd run dev`. Acesse [o painel](http://localhost:5173).

| Serviço | Porta | Disponibilidade nesta etapa |
| --- | ---: | --- |
| API | 8080 | Local, com o comando acima |
| Frontend | 5173 | Local, com o comando acima |
| MySQL | 3306 | Previsto |
| MongoDB | 27017 | Previsto |
| RabbitMQ | 5672 | Previsto |
| Painel RabbitMQ | 15672 | Previsto |

O arquivo `.env.example` documenta os nomes das variáveis e usa valores de exemplo. As aplicações .NET leem variáveis do ambiente do processo. A configuração de Docker Compose será entregue junto às integrações.

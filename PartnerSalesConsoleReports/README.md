# Coletor de Uso do Google Workspace — Partner Sales Console

Aplicativo de console em **C# / .NET 8** para revendedores Google que coleta, para cada cliente do **Partner Sales Console**, o percentual de usuários ativos dos serviços core do Google Workspace (**Gmail, Drive, Meet, Chat**, entre outros) em um intervalo de datas, exportando o resultado em **CSV** e exibindo um resumo no terminal.

## Como funciona

O Partner Sales Console não expõe uma API pública de relatórios de uso. O caminho oficial do Google combina duas APIs:

| Etapa | API | O que faz |
|---|---|---|
| 1 | **Cloud Channel API** (`cloudchannel.googleapis.com`) | Lista os clientes da sua conta de revendedor (os mesmos exibidos no Partner Sales Console). |
| 2 | **Admin SDK Reports API** (`admin.googleapis.com`, recurso `customerUsageReports`) | Para cada cliente, retorna métricas diárias como `gmail:num_7day_active_users`, `drive:num_7day_active_users`, `accounts:num_users` etc. |

O percentual é calculado como:

```
% ativos = usuários ativos do serviço (num_{N}day_active_users) / total de usuários (accounts:num_users) × 100
```

> **Importante:** a Reports API só permite ler dados de um cliente se um administrador dele autorizar a **delegação em todo o domínio** (domain-wide delegation) para a sua conta de serviço. Isso é uma exigência de privacidade do Google — ser revendedor não dá acesso automático aos relatórios de uso dos clientes.

## Pré-requisitos no Google Cloud

1. **Crie um projeto** no [Google Cloud Console](https://console.cloud.google.com) e ative as APIs:
   - *Cloud Channel API*
   - *Admin SDK API*
2. **Crie uma conta de serviço** (IAM e administrador → Contas de serviço) e gere uma **chave JSON**. Guarde o arquivo como `service-account.json` na pasta do projeto (ele está no `.gitignore`).
3. Anote o **Client ID numérico** da conta de serviço (campo `client_id` do JSON).

### Autorização no domínio do revendedor (para listar clientes)

No **Admin Console do seu domínio de revenda** (admin.google.com → Segurança → Controles de API → Delegação em todo o domínio), adicione o Client ID da conta de serviço com o escopo:

```
https://www.googleapis.com/auth/apps.order
```

### Autorização em cada cliente (para ler os relatórios de uso)

Um administrador de **cada cliente** precisa adicionar o mesmo Client ID no Admin Console dele, com o escopo:

```
https://www.googleapis.com/auth/admin.reports.usage.readonly
```

Sem essa autorização o cliente é ignorado (o app avisa no terminal e segue para o próximo).

## Configuração

Copie o exemplo e preencha:

```bash
cp appsettings.example.json appsettings.json
```

```jsonc
{
  "ServiceAccountKeyFile": "service-account.json",
  "Reseller": {
    "AdminEmail": "admin@sua-revenda.com.br",   // admin do domínio da revenda
    "AccountId": "C012abc34"                     // ID da conta Cloud Channel (accounts/{id})
  },
  "DiscoverCustomersFromChannel": true,          // lista clientes automaticamente
  "Customers": [
    { "Domain": "cliente-a.com.br", "AdminEmail": "admin@cliente-a.com.br" }
  ],
  "Services": [ "gmail", "drive", "meet", "chat" ],
  "ActiveUserWindowDays": 7                      // 1, 7 ou 30
}
```

- `Customers` funciona como mapeamento **domínio → administrador impersonado**. Mesmo com a descoberta automática ligada, cada cliente precisa de um `AdminEmail` para ser processado.
- `Services` aceita as categorias de parâmetro da Reports API (`gmail`, `drive`, `meet`, `chat`, `calendar`, `classroom`, `docs`...). Se um serviço não tiver a métrica `num_{N}day_active_users`, o app detecta, avisa e ignora somente aquele parâmetro.

## Uso

```bash
cd PartnerSalesConsoleReports
dotnet run                                    # últimos 7 dias (com defasagem de 4 dias)
dotnet run -- --start 2026-06-01 --end 2026-06-30
dotnet run -- --domains cliente-a.com.br      # apenas clientes específicos
dotnet run -- --out uso-junho.csv             # nome do arquivo de saída
```

| Opção | Descrição | Padrão |
|---|---|---|
| `--start` | Data inicial (`yyyy-MM-dd`) | 6 dias antes de `--end` |
| `--end` | Data final (`yyyy-MM-dd`) | hoje − 4 dias |
| `--domains` | Filtro de domínios, separados por vírgula | todos |
| `--out` | Arquivo CSV de saída | `relatorio-uso-<timestamp>.csv` |
| `--config` | Caminho do arquivo de configuração | `appsettings.json` |

> A Reports API disponibiliza os dados com **defasagem de ~2 a 4 dias**. Datas muito recentes retornam "dados ainda não disponíveis".

## Saída

**CSV** (uma linha por cliente × data × serviço):

```csv
cliente,dominio,data,servico,usuarios_ativos,total_usuarios,percentual_ativos
Cliente A,cliente-a.com.br,2026-06-27,gmail,42,50,84
Cliente A,cliente-a.com.br,2026-06-27,drive,35,50,70
```

**Resumo no terminal** (média do percentual no intervalo):

```
Cliente                             Serviço      Usuários   % Ativos
----------------------------------------------------------------------
cliente-a.com.br                    chat               50      38.0%
cliente-a.com.br                    drive              50      71.4%
cliente-a.com.br                    gmail              50      85.2%
cliente-a.com.br                    meet               50      44.9%
```

## Estrutura do projeto

```
PartnerSalesConsoleReports/
├── Program.cs                        # CLI e orquestração
├── Models/
│   ├── AppConfig.cs                  # configuração (appsettings.json)
│   └── UsageRecord.cs                # medição + cálculo do percentual
├── Services/
│   ├── GoogleAuthFactory.cs          # conta de serviço + delegação de domínio
│   ├── ChannelCustomerService.cs     # clientes via Cloud Channel API
│   ├── UsageReportService.cs         # uso via Admin SDK Reports API
│   └── CsvExporter.cs                # exportação CSV
└── appsettings.example.json          # modelo de configuração
```

## Segurança

- `appsettings.json` e `*.json` de chaves de conta de serviço **não devem ser versionados** (já cobertos pelo `.gitignore` do repositório).
- A conta de serviço usa apenas escopos de **leitura** nos relatórios (`admin.reports.usage.readonly`).
- Prefira rodar com o princípio do menor privilégio: o usuário impersonado em cada cliente precisa apenas do privilégio de acessar relatórios no Admin Console.

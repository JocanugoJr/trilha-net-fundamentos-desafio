using System.Globalization;
using PartnerSalesConsoleReports.Models;
using PartnerSalesConsoleReports.Services;

// Coletor de uso do Google Workspace para clientes do Partner Sales Console.
//
// Uso:
//   dotnet run -- [--config appsettings.json] [--start yyyy-MM-dd] [--end yyyy-MM-dd]
//                 [--domains a.com,b.com] [--out relatorio.csv]
//
// Por padrão coleta os últimos 7 dias encerrando 4 dias atrás (a Reports API
// tem defasagem de ~2 a 4 dias na disponibilização dos dados).

var configPath = GetOption(args, "--config") ?? "appsettings.json";
var outPath = GetOption(args, "--out") ?? $"relatorio-uso-{DateTime.Now:yyyyMMdd-HHmmss}.csv";
var domainsFilter = GetOption(args, "--domains")?
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .ToHashSet(StringComparer.OrdinalIgnoreCase);

var end = ParseDate(GetOption(args, "--end")) ?? DateOnly.FromDateTime(DateTime.Today).AddDays(-4);
var start = ParseDate(GetOption(args, "--start")) ?? end.AddDays(-6);

if (start > end)
{
    Console.Error.WriteLine($"Intervalo inválido: início ({start:yyyy-MM-dd}) posterior ao fim ({end:yyyy-MM-dd}).");
    return 1;
}

AppConfig config;
try
{
    config = AppConfig.Load(configPath);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

Console.WriteLine("=== Coletor de uso do Google Workspace (Partner Sales Console) ===");
Console.WriteLine($"Intervalo: {start:yyyy-MM-dd} a {end:yyyy-MM-dd}");
Console.WriteLine($"Serviços: {string.Join(", ", config.Services)} (janela de atividade: {config.ActiveUserWindowDays} dia(s))");
Console.WriteLine();

// 1. Monta a lista de clientes: configurados manualmente + descobertos via Cloud Channel API.
var customersByDomain = config.Customers
    .Where(c => !string.IsNullOrWhiteSpace(c.Domain))
    .ToDictionary(c => c.Domain, StringComparer.OrdinalIgnoreCase);

if (config.DiscoverCustomersFromChannel)
{
    Console.WriteLine("Descobrindo clientes via Cloud Channel API...");
    try
    {
        using var channelService = new ChannelCustomerService(config);
        var discovered = await channelService.ListCustomersAsync();
        Console.WriteLine($"  {discovered.Count} cliente(s) encontrados no Partner Sales Console.");

        foreach (var customer in discovered)
        {
            if (customersByDomain.TryGetValue(customer.Domain, out var existing))
                existing.DisplayName ??= customer.DisplayName;
            else
                customersByDomain[customer.Domain] = customer;
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"  Falha ao listar clientes via Cloud Channel API: {ex.Message}");
        Console.Error.WriteLine("  Prosseguindo apenas com os clientes configurados em appsettings.json.");
    }
    Console.WriteLine();
}

var customers = customersByDomain.Values
    .Where(c => domainsFilter is null || domainsFilter.Contains(c.Domain))
    .OrderBy(c => c.Domain)
    .ToList();

if (customers.Count == 0)
{
    Console.Error.WriteLine("Nenhum cliente para processar. Configure 'Customers' em appsettings.json ou verifique o filtro --domains.");
    return 1;
}

// 2. Coleta os relatórios de uso de cada cliente.
var allRecords = new List<UsageRecord>();
var skipped = new List<string>();

foreach (var customer in customers)
{
    Console.WriteLine($"Coletando {customer.Domain} ({customer.DisplayName ?? "sem nome"})...");

    if (string.IsNullOrWhiteSpace(customer.AdminEmail))
    {
        skipped.Add(customer.Domain);
        Console.WriteLine("    Ignorado: sem AdminEmail configurado para impersonação (adicione em appsettings.json > Customers).");
        continue;
    }

    try
    {
        using var usageService = new UsageReportService(config, customer);
        var records = await usageService.CollectRangeAsync(start, end);
        allRecords.AddRange(records);
        Console.WriteLine($"    {records.Count} registro(s) coletados.");
    }
    catch (Exception ex)
    {
        skipped.Add(customer.Domain);
        Console.Error.WriteLine($"    Erro: {ex.Message}");
    }
}

Console.WriteLine();

if (allRecords.Count == 0)
{
    Console.Error.WriteLine("Nenhum dado coletado. Verifique as credenciais, a delegação em todo o domínio e o intervalo de datas.");
    return 1;
}

// 3. Exporta o CSV e imprime o resumo (média do percentual de ativos no intervalo).
CsvExporter.Write(outPath, allRecords);
Console.WriteLine($"CSV gerado: {Path.GetFullPath(outPath)}");
Console.WriteLine();
Console.WriteLine($"Resumo — média do percentual de usuários ativos no intervalo:");
Console.WriteLine();

var summary = allRecords
    .Where(r => r.ActivePercentage.HasValue)
    .GroupBy(r => (r.CustomerDomain, r.Service))
    .Select(g => new
    {
        g.Key.CustomerDomain,
        g.Key.Service,
        AvgPct = g.Average(r => r.ActivePercentage!.Value),
        LastTotal = g.OrderBy(r => r.Date).Last().TotalUsers
    })
    .OrderBy(x => x.CustomerDomain)
    .ThenBy(x => x.Service)
    .ToList();

Console.WriteLine($"{"Cliente",-35} {"Serviço",-10} {"Usuários",10} {"% Ativos",10}");
Console.WriteLine(new string('-', 70));
foreach (var row in summary)
{
    Console.WriteLine(
        $"{Truncate(row.CustomerDomain, 35),-35} {row.Service,-10} {row.LastTotal,10} {row.AvgPct.ToString("F1", CultureInfo.InvariantCulture) + "%",10}");
}

if (skipped.Count > 0)
{
    Console.WriteLine();
    Console.WriteLine($"Clientes não processados ({skipped.Count}): {string.Join(", ", skipped)}");
}

return 0;

static string? GetOption(string[] args, string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static DateOnly? ParseDate(string? value) =>
    value is not null
        ? DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture)
        : null;

static string Truncate(string value, int max) =>
    value.Length <= max ? value : value[..(max - 1)] + "…";

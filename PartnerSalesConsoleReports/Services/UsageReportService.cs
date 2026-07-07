using Google;
using Google.Apis.Admin.Reports.reports_v1;
using Google.Apis.Admin.Reports.reports_v1.Data;
using Google.Apis.Services;
using PartnerSalesConsoleReports.Models;

namespace PartnerSalesConsoleReports.Services;

/// <summary>
/// Coleta relatórios de uso de um cliente via Admin SDK Reports API
/// (customerUsageReports), impersonando um administrador do domínio do cliente.
/// </summary>
public class UsageReportService : IDisposable
{
    private const string TotalUsersParameter = "accounts:num_users";

    private readonly ReportsService _service;
    private readonly CustomerConfig _customer;
    private readonly List<string> _services;
    private readonly int _windowDays;

    // Parâmetros que a API rejeitou para este cliente (evita repetir chamadas inválidas).
    private readonly HashSet<string> _unsupportedParameters = new(StringComparer.OrdinalIgnoreCase);

    public UsageReportService(AppConfig config, CustomerConfig customer)
    {
        if (string.IsNullOrWhiteSpace(customer.AdminEmail))
            throw new InvalidOperationException(
                $"Cliente {customer.Domain}: AdminEmail não configurado. Adicione o mapeamento em appsettings.json.");

        _customer = customer;
        _services = config.Services;
        _windowDays = config.ActiveUserWindowDays;

        var credential = GoogleAuthFactory.CreateDelegated(
            config.ServiceAccountKeyFile,
            customer.AdminEmail,
            GoogleAuthFactory.ReportsReadonlyScope);

        _service = new ReportsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "PartnerSalesConsoleReports"
        });
    }

    private string ActiveUsersParameter(string service) => $"{service}:num_{_windowDays}day_active_users";

    /// <summary>
    /// Coleta o uso de todos os serviços configurados para cada dia do intervalo (inclusivo).
    /// </summary>
    public async Task<List<UsageRecord>> CollectRangeAsync(DateOnly start, DateOnly end, CancellationToken ct = default)
    {
        var records = new List<UsageRecord>();

        for (var date = start; date <= end; date = date.AddDays(1))
        {
            var values = await GetParameterValuesAsync(date, ct);
            if (values is null)
            {
                Console.WriteLine($"    [{_customer.Domain}] {date:yyyy-MM-dd}: dados ainda não disponíveis (a API tem defasagem de ~2 a 4 dias).");
                continue;
            }

            values.TryGetValue(TotalUsersParameter, out var totalUsers);

            foreach (var service in _services)
            {
                var parameter = ActiveUsersParameter(service);
                long? activeUsers = values.TryGetValue(parameter, out var v) ? v : null;

                if (activeUsers is null && _unsupportedParameters.Contains(parameter))
                    continue;

                records.Add(new UsageRecord(
                    _customer.Domain,
                    _customer.DisplayName ?? _customer.Domain,
                    date,
                    service,
                    activeUsers,
                    totalUsers));
            }
        }

        return records;
    }

    /// <summary>
    /// Busca todos os parâmetros de uma data em uma única chamada; se a API rejeitar
    /// algum parâmetro (serviço sem métrica de usuários ativos), consulta um a um
    /// e memoriza os não suportados. Retorna null quando a data não tem dados.
    /// </summary>
    private async Task<Dictionary<string, long?>?> GetParameterValuesAsync(DateOnly date, CancellationToken ct)
    {
        var wanted = new List<string> { TotalUsersParameter };
        wanted.AddRange(_services.Select(ActiveUsersParameter).Where(p => !_unsupportedParameters.Contains(p)));

        try
        {
            return await QueryAsync(date, wanted, ct);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            // Requisição combinada rejeitada: identifica os parâmetros inválidos um a um.
            var values = new Dictionary<string, long?>(StringComparer.OrdinalIgnoreCase);
            var anyData = false;

            foreach (var parameter in wanted)
            {
                try
                {
                    var single = await QueryAsync(date, new List<string> { parameter }, ct);
                    if (single is not null)
                    {
                        anyData = true;
                        foreach (var (key, value) in single)
                            values[key] = value;
                    }
                }
                catch (GoogleApiException inner) when (inner.HttpStatusCode == System.Net.HttpStatusCode.BadRequest)
                {
                    if (_unsupportedParameters.Add(parameter))
                        Console.WriteLine($"    [{_customer.Domain}] Parâmetro não suportado pela Reports API: {parameter} (ignorado).");
                }
            }

            return anyData ? values : null;
        }
    }

    private async Task<Dictionary<string, long?>?> QueryAsync(DateOnly date, List<string> parameters, CancellationToken ct)
    {
        var request = _service.CustomerUsageReports.Get(date.ToString("yyyy-MM-dd"));
        request.Parameters = string.Join(",", parameters);

        UsageReports response = await request.ExecuteAsync(ct);

        var report = response.UsageReportsValue?.FirstOrDefault();
        if (report?.Parameters is null || report.Parameters.Count == 0)
            return null;

        var values = new Dictionary<string, long?>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in report.Parameters)
        {
            if (p.Name is not null)
                values[p.Name] = p.IntValue;
        }

        return values;
    }

    public void Dispose() => _service.Dispose();
}

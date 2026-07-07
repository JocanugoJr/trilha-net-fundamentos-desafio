using Google.Apis.Cloudchannel.v1;
using Google.Apis.Services;
using PartnerSalesConsoleReports.Models;

namespace PartnerSalesConsoleReports.Services;

/// <summary>
/// Descobre os clientes do revendedor via Cloud Channel API
/// (a API por trás do Partner Sales Console).
/// </summary>
public class ChannelCustomerService : IDisposable
{
    private readonly CloudchannelService _service;
    private readonly string _accountId;

    public ChannelCustomerService(AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.Reseller.AccountId))
            throw new InvalidOperationException(
                "Reseller.AccountId não configurado. Encontre o ID da conta em " +
                "https://console.cloud.google.com/channel (Configurações da conta de parceiro).");
        if (string.IsNullOrWhiteSpace(config.Reseller.AdminEmail))
            throw new InvalidOperationException("Reseller.AdminEmail não configurado.");

        _accountId = config.Reseller.AccountId;

        var credential = GoogleAuthFactory.CreateDelegated(
            config.ServiceAccountKeyFile,
            config.Reseller.AdminEmail,
            GoogleAuthFactory.ChannelScope);

        _service = new CloudchannelService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "PartnerSalesConsoleReports"
        });
    }

    /// <summary>
    /// Lista todos os clientes da conta do revendedor, retornando domínio e nome de exibição.
    /// </summary>
    public async Task<List<CustomerConfig>> ListCustomersAsync(CancellationToken ct = default)
    {
        var customers = new List<CustomerConfig>();
        string? pageToken = null;

        do
        {
            var request = _service.Accounts.Customers.List($"accounts/{_accountId}");
            request.PageSize = 100;
            request.PageToken = pageToken;

            var response = await request.ExecuteAsync(ct);
            foreach (var customer in response.Customers ?? Enumerable.Empty<Google.Apis.Cloudchannel.v1.Data.GoogleCloudChannelV1Customer>())
            {
                if (string.IsNullOrWhiteSpace(customer.Domain))
                    continue;

                customers.Add(new CustomerConfig
                {
                    Domain = customer.Domain,
                    DisplayName = customer.OrgDisplayName
                });
            }

            pageToken = response.NextPageToken;
        } while (!string.IsNullOrEmpty(pageToken));

        return customers;
    }

    public void Dispose() => _service.Dispose();
}

namespace Coshkat.Infrastructure.Persistence;

public interface ITenantProvider
{
    int GetTenantId();
}

// One trusted tenant per deployment. Never resolve tenant from request input.
public class DefaultTenantProvider(Microsoft.Extensions.Configuration.IConfiguration configuration) : ITenantProvider
{
    public int GetTenantId() => int.TryParse(configuration["Tenancy:TenantId"], out var id) && id > 0 ? id : 1;
}

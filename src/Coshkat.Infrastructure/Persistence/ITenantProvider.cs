namespace Coshkat.Infrastructure.Persistence;

public interface ITenantProvider
{
    int GetTenantId();
}

public class DefaultTenantProvider : ITenantProvider
{
    public int GetTenantId() => 1;
}

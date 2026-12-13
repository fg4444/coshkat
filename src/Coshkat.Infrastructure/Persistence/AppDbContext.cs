using System.Linq.Expressions;
using Coshkat.Domain.Common;
using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using System.Text.Json;

namespace Coshkat.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    private readonly ITenantProvider? _tenantProvider;
    private readonly IHttpContextAccessor? _http;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantProvider tenantProvider)
        : base(options)
    {
        _tenantProvider = tenantProvider;
    }

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantProvider tenantProvider, IHttpContextAccessor http)
        : this(options, tenantProvider) => _http = http;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<ProjectCategory> ProjectCategories => Set<ProjectCategory>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectLocation> ProjectLocations => Set<ProjectLocation>();
    public DbSet<Donor> Donors => Set<Donor>();
    public DbSet<Donation> Donations => Set<Donation>();
    public DbSet<DailyClosing> DailyClosings => Set<DailyClosing>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Soft delete + multi-tenant global query filters
        ApplyGlobalFilters(builder);

        // Rename Identity tables to friendlier names
        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>().ToTable("UserRoles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<string>>().ToTable("UserClaims");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>().ToTable("UserLogins");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>().ToTable("UserTokens");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>>().ToTable("RoleClaims");
    }

    private void ApplyGlobalFilters(ModelBuilder builder)
    {
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            var parameter = Expression.Parameter(clrType, "e");
            Expression? filter = null;

            if (typeof(BaseEntity).IsAssignableFrom(clrType))
            {
                var isDeletedProp = Expression.Property(parameter, nameof(BaseEntity.IsDeleted));
                var notDeleted = Expression.Equal(isDeletedProp, Expression.Constant(false));
                filter = notDeleted;
            }

            if (typeof(ITenantEntity).IsAssignableFrom(clrType))
            {
                var tenantIdProp = Expression.Property(parameter, nameof(ITenantEntity.TenantId));
                var currentTenant = Expression.Call(
                    Expression.Constant(this),
                    nameof(GetCurrentTenantId), Type.EmptyTypes);
                var tenantMatch = Expression.Equal(tenantIdProp, currentTenant);
                filter = filter is null ? tenantMatch : Expression.AndAlso(filter, tenantMatch);
            }

            if (filter is not null)
            {
                var lambda = Expression.Lambda(filter, parameter);
                builder.Entity(clrType).HasQueryFilter(lambda);
            }
        }
    }

    public int GetCurrentTenantId() => _tenantProvider?.GetTenantId() ?? 1;

    public override int SaveChanges()
    {
        return SaveChangesAsync().GetAwaiter().GetResult();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditFields();
        var tracked = ChangeTracker.Entries().Where(e => e.Entity is not AuditLog &&
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        var events = tracked.Select(e => new {
            Entry = e, Action = e.State.ToString(),
            Before = JsonSerializer.Serialize(e.Properties.Where(p => p.IsModified && AuditValue(p.Metadata.Name))
                .ToDictionary(p => p.Metadata.Name, p => p.OriginalValue)),
            After = JsonSerializer.Serialize(e.Properties.Where(p => AuditValue(p.Metadata.Name))
                .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue))
        }).ToList();
        await using var transaction = Database.IsRelational() && Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var count = await base.SaveChangesAsync(cancellationToken);
        foreach (var change in events)
        {
            var entityId = string.Join(",", change.Entry.Properties.Where(p => p.Metadata.IsPrimaryKey())
                .Select(p => p.CurrentValue?.ToString()));
            AuditLogs.Add(new AuditLog {
                TenantId = GetCurrentTenantId(), CreatedAt = DateTime.UtcNow,
                UserId = _http?.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier),
                IpAddress = _http?.HttpContext?.Connection.RemoteIpAddress?.ToString(),
                Action = change.Action, EntityName = change.Entry.Metadata.ClrType.Name,
                EntityId = entityId[..Math.Min(50, entityId.Length)],
                OldValue = change.Before, NewValue = change.After,
                Timestamp = DateTime.UtcNow
            });
        }
        if (events.Count > 0) await base.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return count;
    }

    // Only operational identifiers/state. Never log credentials, tokens or donor PII.
    private static bool AuditValue(string name) => name is "IsActive" or "IsDeleted" or "LocationId" or "TenantId"
        or "Status" or "RoleId" or "UserId" or "Amount" or "DailyClosingId";

    private void ApplyAuditFields()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if ((entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted) &&
                !(entry.State == EntityState.Added && entry.Entity.TenantId == 0) &&
                entry.Entity.TenantId != GetCurrentTenantId())
                throw new InvalidOperationException("Cross-tenant writes are forbidden.");
            if (entry.State == EntityState.Modified &&
                !Equals(entry.Property(nameof(ITenantEntity.TenantId)).OriginalValue, entry.Entity.TenantId))
                throw new InvalidOperationException("Moving records between tenants is forbidden.");
            if (entry.State == EntityState.Added && entry.Entity.TenantId == 0)
            {
                entry.Entity.TenantId = GetCurrentTenantId();
            }
        }
    }
}

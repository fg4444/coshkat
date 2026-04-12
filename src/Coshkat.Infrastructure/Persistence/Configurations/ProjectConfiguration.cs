using Coshkat.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coshkat.Infrastructure.Persistence.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> b)
    {
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.ImageUrl).HasMaxLength(500);
        b.Property(x => x.TargetAmount).HasPrecision(18, 2);

        b.HasOne(x => x.Category)
            .WithMany(c => c.Projects)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.Status);
    }
}

public class ProjectLocationConfiguration : IEntityTypeConfiguration<ProjectLocation>
{
    public void Configure(EntityTypeBuilder<ProjectLocation> b)
    {
        b.HasKey(x => new { x.ProjectId, x.LocationId });

        b.HasOne(x => x.Project)
            .WithMany(p => p.ProjectLocations)
            .HasForeignKey(x => x.ProjectId);

        b.HasOne(x => x.Location)
            .WithMany(l => l.ProjectLocations)
            .HasForeignKey(x => x.LocationId);
    }
}

using Coshkat.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coshkat.Infrastructure.Persistence.Configurations;

public class DonationConfiguration : IEntityTypeConfiguration<Donation>
{
    public void Configure(EntityTypeBuilder<Donation> b)
    {
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.ReceiptNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(10);
        b.Property(x => x.DonorPhoneSnapshot).HasMaxLength(20);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.InKindDescription).HasMaxLength(500);

        b.HasIndex(x => x.ReceiptNumber).IsUnique();
        b.HasIndex(x => x.Date);
        b.HasIndex(x => new { x.LocationId, x.Date });
        b.HasIndex(x => new { x.ProjectId, x.Date });
        b.HasIndex(x => x.EmployeeId);

        b.HasOne(x => x.Donor)
            .WithMany(d => d.Donations)
            .HasForeignKey(x => x.DonorId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.Project)
            .WithMany(p => p.Donations)
            .HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Location)
            .WithMany(l => l.Donations)
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.DailyClosing)
            .WithMany(d => d.Donations)
            .HasForeignKey(x => x.DailyClosingId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Spydersoft.SwingTrade.Data.Entities;

namespace Spydersoft.SwingTrade.Data.Configuration;

public class HoldingsConfiguration :
    IEntityTypeConfiguration<HoldingAccount>, IEntityTypeConfiguration<HoldingsImport>,
    IEntityTypeConfiguration<Position>, IEntityTypeConfiguration<Lot>
{
    public void Configure(EntityTypeBuilder<HoldingAccount> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Broker).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Name).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Last4).HasMaxLength(4);
        builder.HasMany(a => a.Imports).WithOne().HasForeignKey(i => i.AccountId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<HoldingsImport> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Source).IsRequired().HasMaxLength(40);
        builder.HasMany(i => i.Positions).WithOne().HasForeignKey(p => p.ImportId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Ticker).IsRequired().HasMaxLength(16);
        builder.Property(p => p.Description).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Quantity).HasPrecision(20, 6);
        builder.Property(p => p.CostBasis).HasPrecision(18, 4);
        builder.Property(p => p.FilePrice).HasPrecision(18, 4);
        builder.Property(p => p.FileValue).HasPrecision(18, 4);
        builder.HasMany(p => p.Lots).WithOne().HasForeignKey(l => l.PositionId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Lot> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Quantity).HasPrecision(20, 6);
        builder.Property(l => l.CostBasis).HasPrecision(18, 4);
        builder.Property(l => l.Origin).HasConversion<string>().HasMaxLength(30);
    }
}

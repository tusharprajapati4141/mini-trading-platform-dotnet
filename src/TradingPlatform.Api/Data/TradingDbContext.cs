using Microsoft.EntityFrameworkCore;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Data;

public sealed class TradingDbContext : DbContext
{
    public TradingDbContext(DbContextOptions<TradingDbContext> options) : base(options)
    {
    }

    public DbSet<Trade> Trades => Set<Trade>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Trade>(entity =>
        {
            entity.ToTable("Trades");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TradeId).IsUnique();
            entity.HasIndex(e => e.Symbol);
            entity.HasIndex(e => e.Timestamp);

            entity.Property(e => e.TradeId).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Side).IsRequired().HasMaxLength(8);
            entity.Property(e => e.Quantity).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.Price).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.Status).IsRequired().HasMaxLength(16);
            entity.Property(e => e.RejectionReason).HasMaxLength(256);
        });
    }
}

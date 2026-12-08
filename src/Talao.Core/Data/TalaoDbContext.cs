using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Talao.Core.Domain;

namespace Talao.Core.Data;

public sealed class TalaoDbContext(DbContextOptions<TalaoDbContext> options) : DbContext(options)
{
    public DbSet<Raffle> Raffles => Set<Raffle>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<RaffleImage> RaffleImages => Set<RaffleImage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // All timestamps are UTC; make sure they come back from the database marked as such.
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        builder.Properties<decimal>().HavePrecision(10, 2);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Raffle>(e =>
        {
            e.HasIndex(r => r.Slug).IsUnique();
            e.Property(r => r.Slug).HasMaxLength(70);
            e.Property(r => r.Title).HasMaxLength(Raffle.MaxTitleLength);
            e.Property(r => r.Description).HasMaxLength(Raffle.MaxDescriptionLength);
            e.Property(r => r.PrizeName).HasMaxLength(Raffle.MaxPrizeLength);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(10);

            e.OwnsOne(r => r.Pix, pix =>
            {
                pix.Property(p => p.KeyType).HasColumnName("PixKeyType").HasConversion<string>().HasMaxLength(10);
                pix.Property(p => p.Key).HasColumnName("PixKey").HasMaxLength(80);
                pix.Property(p => p.RecipientName).HasColumnName("PixRecipientName").HasMaxLength(PixSettings.MaxRecipientLength);
                pix.Property(p => p.City).HasColumnName("PixCity").HasMaxLength(PixSettings.MaxCityLength);
            });
            e.Navigation(r => r.Pix).IsRequired();

            e.HasMany(r => r.Tickets).WithOne().HasForeignKey(t => t.RaffleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.Reservations).WithOne(r => r.Raffle).HasForeignKey(r => r.RaffleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<RaffleImage>().WithOne().HasForeignKey<RaffleImage>(i => i.RaffleId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Ticket>(e =>
        {
            e.HasKey(t => new { t.RaffleId, t.Number });
            e.HasIndex(t => t.ReservationId);
            e.HasOne(t => t.Reservation).WithMany(r => r.Tickets)
                .HasForeignKey(t => t.ReservationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<Reservation>(e =>
        {
            e.HasIndex(r => r.Code).IsUnique();
            e.HasIndex(r => new { r.RaffleId, r.Status });
            e.HasIndex(r => r.BuyerPhone);
            e.Property(r => r.Code).HasMaxLength(Reservation.CodeLength);
            e.Property(r => r.BuyerName).HasMaxLength(Reservation.MaxNameLength);
            e.Property(r => r.BuyerPhone).HasMaxLength(11);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(10);
        });

        model.Entity<RaffleImage>(e =>
        {
            e.HasKey(i => i.RaffleId);
            e.Property(i => i.ContentType).HasMaxLength(30);
        });
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using _890.Models;

namespace _890.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<RoomType> RoomTypes => Set<RoomType>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("RolePermissions");
            entity.HasIndex(permission => new
            {
                permission.RoleId,
                permission.ControllerName,
                permission.ActionName
            }).IsUnique();
            entity.HasOne(permission => permission.Role)
                .WithMany()
                .HasForeignKey(permission => permission.RoleId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity<RoomType>(entity =>
        {
            entity.ToTable("RoomTypes", table =>
            {
                table.HasCheckConstraint("CK_RoomTypes_Capacity", "Capacity > 0");
                table.HasCheckConstraint("CK_RoomTypes_PricePerNight", "PricePerNight > 0");
            });
            entity.HasIndex(roomType => roomType.Code).IsUnique();
            entity.Property(roomType => roomType.PricePerNight).HasPrecision(18, 2);
            entity.HasData(
                new RoomType
                {
                    Id = 1,
                    Code = "STD",
                    Name = "Tiêu chuẩn",
                    Capacity = 2,
                    PricePerNight = 850000m,
                    IsActive = true
                },
                new RoomType
                {
                    Id = 2,
                    Code = "DLX",
                    Name = "Cao cấp",
                    Capacity = 3,
                    PricePerNight = 1250000m,
                    IsActive = true
                },
                new RoomType
                {
                    Id = 3,
                    Code = "FAM",
                    Name = "Gia đình",
                    Capacity = 4,
                    PricePerNight = 1800000m,
                    IsActive = true
                });
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("Bookings", table =>
            {
                table.HasCheckConstraint("CK_Bookings_DateRange", "CheckOutDate > CheckInDate");
                table.HasCheckConstraint("CK_Bookings_TotalPrice", "TotalPrice > 0");
            });
            entity.HasIndex(booking => booking.Code).IsUnique();
            entity.Property(booking => booking.TotalPrice).HasPrecision(18, 2);
            entity.HasOne(booking => booking.RoomType)
                .WithMany(roomType => roomType.Bookings)
                .HasForeignKey(booking => booking.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            entity.HasData(
                new Booking
                {
                    Id = 1,
                    Code = "BK-0001",
                    CustomerName = "Nguyễn Minh Anh",
                    CheckInDate = new DateOnly(2026, 12, 15),
                    CheckOutDate = new DateOnly(2026, 12, 17),
                    TotalPrice = 1700000m,
                    RoomTypeId = 1
                },
                new Booking
                {
                    Id = 2,
                    Code = "BK-0002",
                    CustomerName = "Trần Hoàng Nam",
                    CheckInDate = new DateOnly(2026, 12, 20),
                    CheckOutDate = new DateOnly(2026, 12, 23),
                    TotalPrice = 3750000m,
                    RoomTypeId = 2
                },
                new Booking
                {
                    Id = 3,
                    Code = "BK-0003",
                    CustomerName = "Lê Thu Hà",
                    CheckInDate = new DateOnly(2026, 12, 28),
                    CheckOutDate = new DateOnly(2026, 12, 29),
                    TotalPrice = 1800000m,
                    RoomTypeId = 3
                });
        });
    }
}

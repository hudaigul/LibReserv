using System;
using System.Collections.Generic;
using LibReserv.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Data;

public partial class LibReservContext : DbContext
{
    public LibReservContext(DbContextOptions<LibReservContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AuditEventType> AuditEventTypes { get; set; }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<BookingHour> BookingHours { get; set; }

    public virtual DbSet<Library> Libraries { get; set; }

    public virtual DbSet<LoginLogoutLog> LoginLogoutLogs { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Seat> Seats { get; set; }

    public virtual DbSet<SeatBooking> SeatBookings { get; set; }

    public virtual DbSet<StudyArea> StudyAreas { get; set; }

    public virtual DbSet<User> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditEventType>(entity =>
        {
            entity.HasIndex(e => e.Code, "UQ_AuditEventTypes_Code").IsUnique();

            entity.Property(e => e.Code)
                .HasMaxLength(40)
                .IsUnicode(false);
            entity.Property(e => e.Label).HasMaxLength(80);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(e => new { e.OccurredAt, e.Id }, "IX_AuditLogs_OccurredAt").IsDescending();

            entity.HasIndex(e => e.UserId, "IX_AuditLogs_UserId");

            entity.Property(e => e.OccurredAt).HasDefaultValueSql("(sysutcdatetime())", "DF_AuditLogs_OccurredAt");
            entity.Property(e => e.Target).HasMaxLength(160);

            entity.HasOne(d => d.EventType).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.EventTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_AuditLogs_AuditEventTypes");

            entity.HasOne(d => d.User).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_AuditLogs_Users");
        });

        modelBuilder.Entity<BookingHour>(entity =>
        {
            entity.HasKey(e => e.StartHour);
        });

        modelBuilder.Entity<Library>(entity =>
        {
            entity.HasIndex(e => e.Name, "UX_Libraries_ActiveName")
                .IsUnique()
                .HasFilter("([IsActive]=(1))");

            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_Libraries_IsActive");
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<LoginLogoutLog>(entity =>
        {
            entity.HasIndex(e => new { e.OccurredAt, e.Id }, "IX_LoginLogoutLogs_OccurredAt").IsDescending();

            entity.HasIndex(e => e.UserId, "IX_LoginLogoutLogs_UserId");

            entity.HasIndex(e => new { e.SessionId, e.EventCode }, "UX_LoginLogoutLogs_Session_Event")
                .IsUnique()
                .HasFilter("([SessionId] IS NOT NULL)");

            entity.Property(e => e.EventCode)
                .HasMaxLength(16)
                .IsUnicode(false);
            entity.Property(e => e.OccurredAt).HasDefaultValueSql("(sysutcdatetime())", "DF_LoginLogoutLogs_OccurredAt");

            entity.HasOne(d => d.User).WithMany(p => p.LoginLogoutLogs)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK_LoginLogoutLogs_Users");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasIndex(e => e.Name, "UQ_Roles_Name").IsUnique();

            entity.Property(e => e.Name).HasMaxLength(20);
        });

        modelBuilder.Entity<Seat>(entity =>
        {
            entity.HasIndex(e => new { e.StudyAreaId, e.Number }, "UX_Seats_ActiveAreaNumber")
                .IsUnique()
                .HasFilter("([IsActive]=(1))");

            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_Seats_IsActive");

            entity.HasOne(d => d.StudyArea).WithMany(p => p.Seats)
                .HasForeignKey(d => d.StudyAreaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Seats_StudyAreas");
        });

        modelBuilder.Entity<SeatBooking>(entity =>
        {
            entity.HasIndex(e => new { e.BookingDate, e.StartHour }, "IX_SeatBookings_Date_Hour").IsDescending();

            entity.HasIndex(e => new { e.UserId, e.BookingDate, e.StartHour }, "IX_SeatBookings_User_Date_Hour").IsDescending(false, true, true);

            entity.HasIndex(e => new { e.SeatId, e.BookingDate, e.StartHour }, "UX_SeatBookings_Seat_Date_Hour")
                .IsUnique()
                .HasFilter("([CancelledAt] IS NULL)");

            entity.HasIndex(e => new { e.UserId, e.BookingDate, e.StartHour }, "UX_SeatBookings_User_Date_Hour")
                .IsUnique()
                .HasFilter("([CancelledAt] IS NULL)");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_SeatBookings_CreatedAt");

            entity.HasOne(d => d.Seat).WithMany(p => p.SeatBookings)
                .HasForeignKey(d => d.SeatId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SeatBookings_Seats");

            entity.HasOne(d => d.StartHourNavigation).WithMany(p => p.SeatBookings)
                .HasForeignKey(d => d.StartHour)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SeatBookings_BookingHours");

            entity.HasOne(d => d.User).WithMany(p => p.SeatBookings)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SeatBookings_Users");
        });

        modelBuilder.Entity<StudyArea>(entity =>
        {
            entity.HasIndex(e => new { e.LibraryId, e.Name }, "UX_StudyAreas_ActiveName")
                .IsUnique()
                .HasFilter("([IsActive]=(1))");

            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_StudyAreas_IsActive");
            entity.Property(e => e.Name).HasMaxLength(100);

            entity.HasOne(d => d.Library).WithMany(p => p.StudyAreas)
                .HasForeignKey(d => d.LibraryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_StudyAreas_Libraries");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.NormalizedEmail, "UQ_Users_NormalizedEmail").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_Users_CreatedAt");
            entity.Property(e => e.DisplayName).HasMaxLength(80);
            entity.Property(e => e.Email).HasMaxLength(254);
            entity.Property(e => e.NormalizedEmail)
                .HasMaxLength(254)
                .UseCollation("Latin1_General_100_BIN2");
            entity.Property(e => e.PasswordHash).HasMaxLength(512);

            entity.HasOne(d => d.Role).WithMany(p => p.UsersNavigation)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Users_Roles");

            entity.HasMany(d => d.Roles).WithMany(p => p.Users)
                .UsingEntity<Dictionary<string, object>>(
                    "AdditionalUserRole",
                    r => r.HasOne<Role>().WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK_AdditionalUserRoles_Roles"),
                    l => l.HasOne<User>().WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.ClientSetNull)
                        .HasConstraintName("FK_AdditionalUserRoles_Users"),
                    j =>
                    {
                        j.HasKey("UserId", "RoleId");
                        j.ToTable("AdditionalUserRoles");
                    });
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}

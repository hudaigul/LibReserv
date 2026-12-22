using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class User
{
    public int Id { get; set; }

    public byte RoleId { get; set; }

    public string DisplayName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string NormalizedEmail { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    public virtual ICollection<LoginLogoutLog> LoginLogoutLogs { get; set; } = new List<LoginLogoutLog>();

    public virtual Role Role { get; set; } = null!;

    public virtual ICollection<SeatBooking> SeatBookings { get; set; } = new List<SeatBooking>();

    public virtual ICollection<Role> Roles { get; set; } = new List<Role>();
}

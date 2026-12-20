using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class SeatBooking
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int SeatId { get; set; }

    public DateOnly BookingDate { get; set; }

    public byte StartHour { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public virtual Seat Seat { get; set; } = null!;

    public virtual BookingHour StartHourNavigation { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}

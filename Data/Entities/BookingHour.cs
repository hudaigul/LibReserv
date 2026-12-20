using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class BookingHour
{
    public byte StartHour { get; set; }

    public virtual ICollection<SeatBooking> SeatBookings { get; set; } = new List<SeatBooking>();
}

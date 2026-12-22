using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class Seat
{
    public int Id { get; set; }

    public int StudyAreaId { get; set; }

    public int Number { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<SeatBooking> SeatBookings { get; set; } = new List<SeatBooking>();

    public virtual StudyArea StudyArea { get; set; } = null!;
}

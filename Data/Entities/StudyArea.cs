using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class StudyArea
{
    public int Id { get; set; }

    public int LibraryId { get; set; }

    public string Name { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual Library Library { get; set; } = null!;

    public virtual ICollection<Seat> Seats { get; set; } = new List<Seat>();
}

using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class Library
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public virtual ICollection<StudyArea> StudyAreas { get; set; } = new List<StudyArea>();
}

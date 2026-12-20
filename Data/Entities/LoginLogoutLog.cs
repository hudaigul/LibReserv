using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class LoginLogoutLog
{
    public long Id { get; set; }

    public int? UserId { get; set; }

    public string EventCode { get; set; } = null!;

    public Guid? SessionId { get; set; }

    public DateTime OccurredAt { get; set; }

    public virtual User? User { get; set; }
}

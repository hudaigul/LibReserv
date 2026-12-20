using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class AuditLog
{
    public long Id { get; set; }

    public int UserId { get; set; }

    public byte EventTypeId { get; set; }

    public string? Target { get; set; }

    public DateTime OccurredAt { get; set; }

    public virtual AuditEventType EventType { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}

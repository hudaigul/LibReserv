using System;
using System.Collections.Generic;

namespace LibReserv.Data.Entities;

public partial class AuditEventType
{
    public byte Id { get; set; }

    public string Code { get; set; } = null!;

    public string Label { get; set; } = null!;

    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}

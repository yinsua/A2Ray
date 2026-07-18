namespace A2Ray.Core.Diagnostics;

public sealed record AppLogEntry(DateTimeOffset Timestamp, string Level, string Message);

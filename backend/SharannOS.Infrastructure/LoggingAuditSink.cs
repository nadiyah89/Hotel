using SharannOS.Application;
using Microsoft.Extensions.Logging;

namespace SharannOS.Infrastructure;

public sealed class LoggingAuditSink(ILogger<LoggingAuditSink> logger) : IAuditSink
{
    public Task RecordAsync(AuditEvent auditEvent, CancellationToken ct = default)
    {
        logger.LogInformation("AUDIT {Action} actor={ActorId} resource={Resource} resourceId={ResourceId} at={OccurredAt}",
            auditEvent.Action, auditEvent.ActorId, auditEvent.Resource, auditEvent.ResourceId, auditEvent.OccurredAt);
        return Task.CompletedTask;
    }
}

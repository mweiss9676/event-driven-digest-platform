using Bundler.Models;

namespace Bundler.Rendering;

abstract class EmailRendererBase
{
    public EmailPayload Render(ReadyBundle bundle, Guid runId)
    {
        var items = bundle.Items
            .Select(vn => new RenderedItem(vn.Content.Title, vn.Content.Url, vn.Content.PublishedAtUtc))
            .ToList();

        var bodyLines = items.Select(RenderBodyLine).ToList();

        return new EmailPayload(
            BundleId: Guid.NewGuid(),
            RunId: runId,
            UserId: bundle.Key.UserId,
            ItemType: bundle.Key.ItemType,
            Date: bundle.Key.Date,
            Subject: RenderSubject(bundle.Items),
            BodyLines: bodyLines,
            Items: items,
            ReadyReason: bundle.Reason.ToString(),
            GeneratedAtUtc: DateTimeOffset.UtcNow);
    }

    protected abstract string RenderSubject(IReadOnlyList<ValidatedNotification> items);
    protected abstract string RenderBodyLine(RenderedItem item);
}

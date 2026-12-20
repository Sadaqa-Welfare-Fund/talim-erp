using System.Text.Json;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.Notifications.Infrastructure.Options;
using Talim.Erp.Notifications.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

public class NotificationContentBuilderTests
{
    private static NotificationContentBuilder BuildSut(
        INotificationTemplateRepository? templates = null, string portalBaseUrl = "http://localhost:3000") =>
        new(
            templates ?? new Mock<INotificationTemplateRepository>().Object,
            NullLogger<NotificationContentBuilder>.Instance,
            Options.Create(new PortalOptions { BaseUrl = portalBaseUrl }));

    /// <summary>A repository stub holding one REAL embedded template — the seed's own content, loaded through
    /// EmailTemplateLoader — so these tests render the actual HTML that ships, not a hand-written stand-in.</summary>
    private static INotificationTemplateRepository RealTemplate(string key, string subjectTemplate = "{{Headline}}")
    {
        var template = NotificationTemplate.Create(
            key, subjectTemplate, EmailTemplateLoader.LoadTemplate(key), isHtml: true, DateTimeOffset.UtcNow);
        var repository = new Mock<INotificationTemplateRepository>();
        repository
            .Setup(r => r.GetByKeyAsync(key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(template);
        return repository.Object;
    }

    private static Notification QueuedWith(string subject, string? metadataJson) => Notification.Queue(
        NotificationChannel.Email,
        NotificationRecipient.Create(string.Empty, "user@example.com", null),
        subject,
        "Body",
        templateKey: null,
        metadataJson: metadataJson,
        nowUtc: DateTimeOffset.UtcNow);

    [Fact]
    public async Task BuildAsync_strips_crlf_from_subject()
    {
        var notification = QueuedWith("Hello\r\nBcc: evil@example.com", metadataJson: null);

        var result = await BuildSut().BuildAsync(notification);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain('\r', result.Value.Subject);
        Assert.DoesNotContain('\n', result.Value.Subject);
    }

    [Theory]
    [InlineData("Hello\rBcc: evil")]
    [InlineData("Hello\nBcc: evil")]
    public async Task BuildAsync_strips_lone_cr_or_lf_from_subject(string rawSubject)
    {
        var result = await BuildSut().BuildAsync(QueuedWith(rawSubject, metadataJson: null));

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain('\r', result.Value.Subject);
        Assert.DoesNotContain('\n', result.Value.Subject);
    }

    [Fact]
    public async Task BuildAsync_drops_protocol_relative_action_url()
    {
        var metadataJson = JsonSerializer.Serialize(new Dictionary<string, string> { ["ActionUrl"] = "//evil.com/x" });
        var result = await BuildSut().BuildAsync(QueuedWith("Subject", metadataJson));

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain("evil.com", result.Value.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BuildAsync_drops_non_http_action_url()
    {
        var metadataJson = JsonSerializer.Serialize(new Dictionary<string, string> { ["ActionUrl"] = "javascript:alert(1)" });
        var notification = QueuedWith("Subject", metadataJson);

        var result = await BuildSut().BuildAsync(notification);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain("javascript:", result.Value.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BuildAsync_keeps_http_action_url()
    {
        var metadataJson = JsonSerializer.Serialize(new Dictionary<string, string> { ["ActionUrl"] = "https://example.com/accept" });
        var notification = QueuedWith("Subject", metadataJson);

        var result = await BuildSut().BuildAsync(notification);

        Assert.True(result.IsSuccess);
        Assert.Contains("https://example.com/accept", result.Value.Body);
    }

    [Fact]
    public async Task BuildAsync_html_encodes_fallback_body_when_template_row_missing()
    {
        // TemplateKey is set but the template row is absent → fallback path. The stored body must be HTML-encoded
        // (wrapped in the branded layout) exactly like the no-template path, not emitted raw with isHtml=true
        // (an HTML-injection/XSS vector). The mocked repository returns null for GetByKeyAsync.
        var notification = Notification.Queue(
            NotificationChannel.Email,
            NotificationRecipient.Create(string.Empty, "user@example.com", null),
            "Subject",
            "<script>alert('xss')</script>",
            templateKey: "does-not-exist",
            metadataJson: null,
            nowUtc: DateTimeOffset.UtcNow);

        var result = await BuildSut().BuildAsync(notification);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain("<script>", result.Value.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", result.Value.Body, StringComparison.OrdinalIgnoreCase);
    }

    // ── The PortalUrl built-in token and the SRM templates ────────────────────

    private static Notification TemplatedTask(string templateKey, IReadOnlyDictionary<string, string> metadata) =>
        Notification.Queue(
            NotificationChannel.Email,
            NotificationRecipient.Create(string.Empty, "user@example.com", null),
            "A task was assigned to you",
            "You have been assigned the task \"Collect the MoU\".",
            templateKey,
            JsonSerializer.Serialize(metadata),
            nowUtc: DateTimeOffset.UtcNow);

    [Theory]
    [InlineData("srm.task-assigned")]
    [InlineData("srm.task-reassigned")]
    [InlineData("srm.campaign-assigned")]
    [InlineData("srm.project-assigned")]
    public async Task The_srm_templates_render_title_and_an_absolute_cta(string key)
    {
        var metadata = new Dictionary<string, string>
        {
            ["Headline"] = "A task was assigned to you",
            ["Message"] = "You have been assigned the task \"Collect the MoU\".",
            ["Title"] = "Collect the MoU",
            ["ActionUrl"] = "/tasks/42",
        };

        var result = await BuildSut(RealTemplate(key)).BuildAsync(TemplatedTask(key, metadata));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsHtml);
        Assert.Equal("A task was assigned to you", result.Value.Subject);
        Assert.Contains("Collect the MoU", result.Value.Body);
        Assert.Contains("href=\"http://localhost:3000/tasks/42\"", result.Value.Body);
    }

    [Fact]
    public async Task The_portal_url_comes_from_configuration()
    {
        var metadata = new Dictionary<string, string> { ["ActionUrl"] = "/tasks/42" };

        var result = await BuildSut(RealTemplate("srm.task-assigned"), portalBaseUrl: "https://erp.example.org/")
            .BuildAsync(TemplatedTask("srm.task-assigned", metadata));

        // Trailing slash trimmed at use; the CTA composes base + relative action path.
        Assert.Contains("href=\"https://erp.example.org/tasks/42\"", result.Value.Body);
    }

    /// <summary>The token is the system's, not the caller's: a producer must never be able to point the CTA
    /// at another origin by smuggling a PortalUrl metadata entry.</summary>
    [Fact]
    public async Task Caller_metadata_cannot_override_the_portal_url()
    {
        var metadata = new Dictionary<string, string>
        {
            ["ActionUrl"] = "/tasks/42",
            ["PortalUrl"] = "https://evil.example.com",
        };

        var result = await BuildSut(RealTemplate("srm.task-assigned"))
            .BuildAsync(TemplatedTask("srm.task-assigned", metadata));

        Assert.DoesNotContain("evil.example.com", result.Value.Body);
        Assert.Contains("href=\"http://localhost:3000/tasks/42\"", result.Value.Body);
    }
}

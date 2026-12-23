using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using ReleaseForge.Application.Ports;
using ReleaseForge.Infrastructure.Email;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

/// <summary>
/// Exercises the real MailKit transport and MIME composition against a tiny in-process SMTP
/// sink, then inspects the .eml bytes the server received.
/// </summary>
public class SmtpEmailSinkTests
{
    [Fact]
    public async Task InlineImages_ArriveInTheRealEmlAsCidLinkedResources()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };
        var contentId = "abc123@releaseforge.local";
        var email = new OutgoingEmail(
            "deployments@releaseforge.local",
            "ReleaseForge Deployments",
            ["lead@example.com"],
            ["audit@example.com"],
            "Deployment: Checkout\r\nBcc: attacker@example.com",
            $"<p>See screenshot</p><img src=\"cid:{contentId}\">",
            "<root@releaseforge.local>",
            null,
            null,
            [new OutgoingEmailInlineImage(contentId, "image/png", "inline-1.png", png)]);

        await using var sink = new LocalSmtpSink();
        var settings = new SmtpSettings(
            "127.0.0.1",
            sink.Port,
            UseStartTls: false,
            User: string.Empty,
            Password: string.Empty,
            FromAddress: "deployments@releaseforge.local",
            FromName: "ReleaseForge Deployments",
            Enabled: true,
            TimeoutSeconds: 10);

        var sender = new SmtpEmailSender(settings, NullLogger<SmtpEmailSender>.Instance);
        await sender.SendAsync(email);

        var raw = await sink.WaitForMessageAsync(TimeSpan.FromSeconds(10));
        var eml = raw.Replace("\r\n", "\n");

        // Header injection is stripped before the message reaches the server.
        Assert.DoesNotContain("\nBcc: attacker@example.com", eml);
        Assert.Contains("Subject: Deployment: Checkout Bcc: attacker@example.com", eml);

        // The received bytes are a real multipart/related message with an inline PNG.
        var parsed = MimeMessage.Load(new MemoryStream(Encoding.UTF8.GetBytes(raw)));
        Assert.True(parsed.Body is MultipartRelated);
        var related = (MultipartRelated)parsed.Body;
        var htmlPart = Assert.IsType<TextPart>(related[0]);
        Assert.Contains($"cid:{contentId}", htmlPart.Text);

        var resource = Assert.IsType<MimePart>(related[1]);
        Assert.Equal(contentId, resource.ContentId);
        Assert.Equal("image/png", resource.ContentType.MimeType);
        Assert.Equal(ContentDisposition.Inline, resource.ContentDisposition?.Disposition);
        Assert.Equal(png, ReadBytes(resource));

        Assert.Contains("Content-ID:", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("multipart/related", raw, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] ReadBytes(MimePart part)
    {
        using var stream = new MemoryStream();
        part.Content.DecodeTo(stream);
        return stream.ToArray();
    }

    /// <summary>Minimal SMTP server that captures one DATA payload and returns it as raw text.</summary>
    private sealed class LocalSmtpSink : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly TaskCompletionSource<string> _message =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _acceptLoop;

        public LocalSmtpSink()
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        public int Port { get; }

        public async Task<string> WaitForMessageAsync(TimeSpan timeout)
        {
            using var timeoutCts = new CancellationTokenSource(timeout);
            using var registration = timeoutCts.Token.Register(() =>
                _message.TrySetException(new TimeoutException("The SMTP sink did not receive a message.")));

            return await _message.Task;
        }

        private async Task AcceptLoopAsync()
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false);
                await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };

                await writer.WriteLineAsync("220 local-smtp ready");

                var inData = false;
                var dataLines = new List<string>();

                while (!_stop.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(_stop.Token);
                    if (line is null)
                        break;

                    if (inData)
                    {
                        if (line == ".")
                        {
                            inData = false;
                            _message.TrySetResult(string.Join("\r\n", dataLines) + "\r\n");
                            dataLines.Clear();
                            await writer.WriteLineAsync("250 2.0.0 OK");
                        }
                        else
                        {
                            dataLines.Add(line.StartsWith("..", StringComparison.Ordinal) ? line[1..] : line);
                        }

                        continue;
                    }

                    var upper = line.ToUpperInvariant();

                    if (upper.StartsWith("EHLO", StringComparison.Ordinal))
                    {
                        await writer.WriteLineAsync("250-local-smtp");
                        await writer.WriteLineAsync("250 AUTH PLAIN LOGIN");
                    }
                    else if (upper.StartsWith("MAIL FROM:", StringComparison.Ordinal) ||
                             upper.StartsWith("RCPT TO:", StringComparison.Ordinal))
                    {
                        await writer.WriteLineAsync("250 2.0.0 OK");
                    }
                    else if (upper == "DATA")
                    {
                        inData = true;
                        await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                    }
                    else if (upper == "QUIT")
                    {
                        await writer.WriteLineAsync("221 2.0.0 Bye");
                        break;
                    }
                    else
                    {
                        await writer.WriteLineAsync("250 2.0.0 OK");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Shutting down.
            }
            catch (IOException)
            {
                // Client disconnected.
            }
        }

        public async ValueTask DisposeAsync()
        {
            _stop.Cancel();
            _listener.Stop();

            try
            {
                await _acceptLoop;
            }
            catch (OperationCanceledException)
            {
            }

            _stop.Dispose();
        }
    }
}

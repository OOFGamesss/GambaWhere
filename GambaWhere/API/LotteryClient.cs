using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using GambaWhere.Models;
using PropKit.Web;

namespace GambaWhere.API;

public sealed class LotteryClient : IDisposable
{
    public const int NotEnoughGil = 402;
    public const int Banned = 403;
    public const int SalesClosed = 409;

    private const string LiveAddress = "https://api.oofgames.fyi/v1/";
    private const string SessionCookie = "account_session";
    private const string ClientName = "plugin";
    private const int LargestReplyBytes = 1024 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectNullableAnnotations = true,
        Converters = { new UtcDateTimeConverter() },
    };

    private readonly Uri _address;
    private readonly IPluginLog _log;
    private readonly HttpClient _http;
    private readonly CancellationTokenSource _cancellation = new();

    public LotteryClient(string customAddress, IPluginLog log)
    {
        _address = ServiceAddress.Choose(customAddress, LiveAddress);
        _log = log;

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        };

        _http = new HttpClient(handler) { Timeout = Timeout, MaxResponseContentBufferSize = LargestReplyBytes };
    }

    public async Task<ServiceReply<LotteryView>> CurrentAsync()
    {
        var reply = await SendAsync(HttpMethod.Get, "lottery/current", null, "").ConfigureAwait(false);
        return Read<LotteryView>(reply);
    }

    public async Task<ServiceReply<LotterySignIn>> SignInAsync(string passcode)
    {
        var body = new LotterySignInRequest(passcode, ClientName);
        var reply = await SendAsync(HttpMethod.Post, "account/login", body, "").ConfigureAwait(false);

        var wallet = Read<LotteryWallet>(reply).Data;
        if (wallet == null || reply.Session.Length == 0)
            return new ServiceReply<LotterySignIn>(null, reply.Status);

        return new ServiceReply<LotterySignIn>(new LotterySignIn(wallet, reply.Session), reply.Status);
    }

    public Task SignOutAsync(string session) => SendAsync(HttpMethod.Post, "account/logout", null, session);

    public async Task<ServiceReply<LotteryWallet>> WalletAsync(string session)
    {
        var reply = await SendAsync(HttpMethod.Get, "account/wallet", null, session).ConfigureAwait(false);
        return Read<LotteryWallet>(reply);
    }

    public async Task<ServiceReply<LotteryTickets>> TicketsAsync(string session)
    {
        var reply = await SendAsync(HttpMethod.Get, "lottery/tickets", null, session).ConfigureAwait(false);
        return Read<LotteryTickets>(reply);
    }

    public async Task<ServiceReply<LotteryPurchase>> BuyAsync(string session, IReadOnlyList<LotteryLine> lines)
    {
        var body = new LotteryPurchaseRequest(lines);
        var reply = await SendAsync(HttpMethod.Post, "lottery/tickets", body, session).ConfigureAwait(false);
        return Read<LotteryPurchase>(reply);
    }

    private async Task<RawReply> SendAsync(HttpMethod method, string path, object? body, string session)
    {
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(_address, path));
            if (session.Length > 0)
                request.Headers.Add("Cookie", $"{SessionCookie}={session}");

            if (body != null)
            {
                var json = JsonSerializer.Serialize(body, body.GetType(), JsonOptions);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            using var response = await _http.SendAsync(request, _cancellation.Token).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(_cancellation.Token).ConfigureAwait(false);

            var status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
                return new RawReply(status, text, ReadSession(response));

            _log.Debug($"The lottery server answered {path} with {status}");
            return new RawReply(status, "", "");
        }
        catch (Exception exception)
        {
            _log.Debug($"The lottery server could not be reached for {path}: {exception.GetType().Name}");
            return new RawReply(ServiceReply<LotteryView>.NoAnswer, "", "");
        }
    }

    private ServiceReply<T> Read<T>(RawReply reply)
        where T : class
    {
        if (reply.Text.Length == 0)
            return new ServiceReply<T>(null, reply.Status);

        try
        {
            var data = JsonSerializer.Deserialize<T>(reply.Text, JsonOptions);
            return new ServiceReply<T>(data, reply.Status);
        }
        catch (JsonException exception)
        {
            _log.Debug($"The lottery server sent something unexpected at {exception.Path}");
            return new ServiceReply<T>(null, reply.Status);
        }
    }

    private static string ReadSession(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
            return "";

        const string start = $"{SessionCookie}=";
        foreach (var cookie in cookies)
        {
            if (!cookie.StartsWith(start, StringComparison.Ordinal))
                continue;

            var end = cookie.IndexOf(';');
            return end < 0 ? cookie[start.Length..] : cookie[start.Length..end];
        }

        return "";
    }

    private readonly record struct RawReply(int Status, string Text, string Session);

    public void Dispose()
    {
        _cancellation.Cancel();
        _http.Dispose();
        _cancellation.Dispose();
    }
}

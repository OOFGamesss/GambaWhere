using System;
using System.Threading.Tasks;
using GambaWhere.API;
using GambaWhere.Config;
using GambaWhere.Models;
using PropKit.Web;

namespace GambaWhere.Services;

public sealed class LotteryAccount
{
    private const double ShortestWalletGapSeconds = 3d;
    private const int StatusTooShort = 422;

    private readonly LotteryClient _client;
    private readonly Configuration _config;

    private Task<ServiceReply<LotterySignIn>>? _signingIn;
    private Task<ServiceReply<LotteryWallet>>? _loadingWallet;
    private DateTime _walletAskedAt = DateTime.MinValue;
    private bool _isWalletWanted;

    public LotteryAccount(LotteryClient client, Configuration config)
    {
        _client = client;
        _config = config;
    }

    public string Session => _config.LotterySession;

    public bool IsSignedIn => Session.Length > 0;

    public bool IsSigningIn => _signingIn != null;

    public LotteryWallet? Wallet { get; private set; }

    public string Problem { get; private set; } = "";

    public void Tick()
    {
        FinishSigningIn();
        FinishWallet();
        StartWallet();
    }

    public void SignIn(string passcode)
    {
        var typed = passcode.Trim();
        if (IsSigningIn || IsSignedIn || typed.Length == 0)
            return;

        Problem = "";
        _signingIn = _client.SignInAsync(typed);
    }

    public void SignOut()
    {
        if (!IsSignedIn)
            return;

        _ = _client.SignOutAsync(Session);
        Problem = "";
        Keep("", null);
    }

    public void EndSession()
    {
        if (!IsSignedIn)
            return;

        Keep("", null);
        Problem = "You are signed out, because your sign-in ran out or you signed in somewhere else. Sign in again to carry on.";
    }

    public void RefreshWallet() => _isWalletWanted = true;

    public void LearnAvailable(long available)
    {
        if (Wallet != null)
            Wallet = Wallet with { Available = available };
    }

    private void FinishSigningIn()
    {
        if (_signingIn is not { IsCompleted: true })
            return;

        var reply = _signingIn.Result;
        _signingIn = null;

        if (reply.Data is { } signIn)
            Keep(signIn.Session, signIn.Wallet);
        else
            Problem = DescribeSignInProblem(reply.Status);
    }

    private void StartWallet()
    {
        var secondsAgo = (DateTime.UtcNow - _walletAskedAt).TotalSeconds;
        var isTooSoon = _loadingWallet != null || secondsAgo < ShortestWalletGapSeconds;
        if (!_isWalletWanted || !IsSignedIn || isTooSoon)
            return;

        _isWalletWanted = false;
        _walletAskedAt = DateTime.UtcNow;
        _loadingWallet = _client.WalletAsync(Session);
    }

    private void FinishWallet()
    {
        if (_loadingWallet is not { IsCompleted: true })
            return;

        var reply = _loadingWallet.Result;
        _loadingWallet = null;

        if (reply.Data is { } wallet)
            Wallet = wallet;
        else if (reply.Status == ServiceReply<LotteryWallet>.Unauthorised)
            EndSession();
    }

    private void Keep(string session, LotteryWallet? wallet)
    {
        _loadingWallet = null;
        _walletAskedAt = wallet == null ? DateTime.MinValue : DateTime.UtcNow;
        Wallet = wallet;
        _config.LotterySession = session;
        _config.Save();
    }

    private static string DescribeSignInProblem(int status) => status switch
    {
        ServiceReply<LotterySignIn>.Unauthorised => "That passcode is not right. Check it, or ask an OOF Games host for a new one.",
        StatusTooShort => "That passcode is not complete. It looks like OOF-XXXX-XXXX-XXXX.",
        LotteryClient.Banned => "This account cannot be used right now. Ask an OOF Games host about it.",
        ServiceReply<LotterySignIn>.TooManyRequests => "That was too many tries. Wait a minute and try again.",
        _ => "The lottery server cannot be reached. Try again shortly.",
    };
}

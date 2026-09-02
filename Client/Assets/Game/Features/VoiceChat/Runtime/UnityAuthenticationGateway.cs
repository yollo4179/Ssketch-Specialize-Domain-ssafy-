using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;

/// <summary>서버 토큰 연동 전 Dashboard 환경에서 Vivox를 검증하기 위한 Unity Authentication 경계입니다.</summary>
public interface IUnityAuthenticationGateway
{
    Task EnsureSignedInAsync(ulong gamePlayerId);
    void SignOut();
}

public sealed class UnityAuthenticationGateway : IUnityAuthenticationGateway
{
    private const string ProfilePrefix = "game_";

    public async Task EnsureSignedInAsync(ulong gamePlayerId)
    {
        if (gamePlayerId == 0)
            throw new ArgumentOutOfRangeException(nameof(gamePlayerId));

        IAuthenticationService authentication = AuthenticationService.Instance;
        string expectedProfile = ProfilePrefix + gamePlayerId;

        if (authentication.IsSignedIn &&
            string.Equals(authentication.Profile, expectedProfile, StringComparison.Ordinal))
            return;

        if (authentication.IsSignedIn)
            authentication.SignOut();

        if (!string.Equals(authentication.Profile, expectedProfile, StringComparison.Ordinal))
            authentication.SwitchProfile(expectedProfile);

        await authentication.SignInAnonymouslyAsync();
    }

    public void SignOut()
    {
        IAuthenticationService authentication = AuthenticationService.Instance;
        if (authentication.IsSignedIn)
            authentication.SignOut();
    }
}

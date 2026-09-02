using System;

/// <summary>
/// 로컬 사용자 프로필의 읽기 전용 계약입니다. UI와 게임 기능은 이 계약만 사용하고,
/// 프로필 변경은 <see cref="UserProfileManager"/>를 통해서만 수행합니다.
/// </summary>
public interface IReadOnlyUserProfile
{
    bool HasNickname { get; }
    string Nickname { get; }
    event Action Changed;
}

/// <summary>
/// 사용자 프로필 검증, JSON 저장과 전역 상태 변경을 한 경계에서 관리합니다.
/// </summary>
public sealed class UserProfileManager : IReadOnlyUserProfile
{
    private readonly LocalProfileStore _store;
    private string _nickname = string.Empty;
    private bool _isInitialized;

    public UserProfileManager()
        : this(new LocalProfileStore())
    {
    }

    public UserProfileManager(string profilePath)
        : this(new LocalProfileStore(profilePath))
    {
    }

    internal UserProfileManager(LocalProfileStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public bool HasNickname => NicknameValidator.TryValidate(_nickname, out _);
    public string Nickname => _nickname;
    public event Action Changed;

    public void Initialize()
    {
        if (_isInitialized)
            return;

        _isInitialized = true;
        _nickname = _store.TryLoadNickname(out string nickname)
            ? nickname
            : string.Empty;
    }

    public bool ChangeNickname(string nickname)
    {
        EnsureInitialized();
        if (!NicknameValidator.TryValidate(nickname, out string error))
            throw new ArgumentException(error, nameof(nickname));

        string validated = nickname.Trim();
        _store.SaveNickname(validated);
        if (string.Equals(_nickname, validated, StringComparison.Ordinal))
            return false;

        _nickname = validated;
        Changed?.Invoke();
        return true;
    }

    private void EnsureInitialized()
    {
        if (!_isInitialized)
            throw new InvalidOperationException("UserProfileManager.Initialize()를 먼저 호출해야 합니다.");
    }
}

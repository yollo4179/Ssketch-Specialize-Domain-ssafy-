using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 시작 화면에서 사용하는 로컬 게스트 프로필을 JSON으로 저장합니다.
/// 서버가 접속마다 발급하는 PlayerId는 저장하지 않고 닉네임만 보관합니다.
/// </summary>
internal sealed class LocalProfileStore
{
    private const int CurrentVersion = 1;
    private const string ProfileDirectoryName = "json";
    private const string ProfileFileName = "userProfils.json";

    [Serializable]
    private sealed class ProfileData
    {
        public int version = CurrentVersion;
        public string nickname = string.Empty;
    }

    private readonly string _profilePath;

    internal LocalProfileStore()
        : this(GetDefaultProfilePath())
    {
    }

    internal LocalProfileStore(string profilePath)
    {
        if (string.IsNullOrWhiteSpace(profilePath))
            throw new ArgumentException("프로필 파일 경로가 비어 있습니다.", nameof(profilePath));

        _profilePath = profilePath;
    }

    internal string ProfilePath => _profilePath;

    private static string GetDefaultProfilePath()
    {
        string applicationRoot = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrWhiteSpace(applicationRoot))
            applicationRoot = Application.persistentDataPath;

        return Path.Combine(applicationRoot, ProfileDirectoryName, ProfileFileName);
    }

    internal bool TryLoadNickname(out string nickname)
    {
        nickname = string.Empty;
        if (!File.Exists(_profilePath))
            return false;

        try
        {
            string json = File.ReadAllText(_profilePath, Encoding.UTF8);
            ProfileData data = JsonUtility.FromJson<ProfileData>(json);
            if (data == null || data.version != CurrentVersion)
                return false;

            string sanitized = NicknameValidator.Sanitize(data.nickname);
            if (sanitized.Length == 0)
            {
                File.Delete(_profilePath);
                return false;
            }

            if (!NicknameValidator.TryValidate(sanitized, out _))
                return false;

            if (!string.Equals(data.nickname, sanitized, StringComparison.Ordinal))
                WriteProfile(sanitized);

            nickname = sanitized;
            return true;
        }
        catch (Exception exception) when (
            exception is IOException ||
            exception is UnauthorizedAccessException ||
            exception is ArgumentException)
        {
            return false;
        }
    }

    internal void SaveNickname(string nickname)
    {
        if (!NicknameValidator.TryValidate(nickname, out string error))
            throw new ArgumentException(error, nameof(nickname));

        WriteProfile(nickname);
    }

    private void WriteProfile(string nickname)
    {
        string directory = Path.GetDirectoryName(_profilePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        ProfileData data = new ProfileData { nickname = nickname ?? string.Empty };
        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(_profilePath, json, new UTF8Encoding(false));
    }
}

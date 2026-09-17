using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>프로필 저장소와 같은 앱 루트/json 패턴의 설정 파일 저장소입니다.</summary>
internal sealed class LocalSettingsStore
{
    internal const int CurrentVersion = 2;
    private readonly string _path;

    internal LocalSettingsStore() : this(DefaultPath()) { }

    internal LocalSettingsStore(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("설정 파일 경로가 비어 있습니다.", nameof(path));
        _path = path;
    }

    internal string Path => _path;

    internal bool TryLoad(out SettingsValues values)
    {
        values = null;
        if (!File.Exists(_path))
            return false;

        try
        {
            SettingsValues parsed = JsonUtility.FromJson<SettingsValues>(
                File.ReadAllText(_path, Encoding.UTF8));
            if (parsed == null || parsed.version != CurrentVersion ||
                parsed.display == null || parsed.audio == null || parsed.gameplay == null)
            {
                LogPrinter.LogWarning("설정 파일 버전 또는 형식이 맞지 않아 기본값을 사용합니다.");
                return false;
            }

            values = parsed;
            return true;
        }
        catch (Exception exception) when (
            exception is IOException || exception is UnauthorizedAccessException ||
            exception is ArgumentException || exception is OverflowException)
        {
            LogPrinter.LogWarning($"설정 파일을 읽지 못해 기본값을 사용합니다: {exception.Message}");
            return false;
        }
    }

    internal void Save(SettingsValues values)
    {
        if (values == null)
            throw new ArgumentNullException(nameof(values));
        string directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        string json = JsonUtility.ToJson(values, true);
        File.WriteAllText(_path, json, new UTF8Encoding(false));
    }

    private static string DefaultPath()
    {
        string root = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrWhiteSpace(root))
            root = Application.persistentDataPath;
        return System.IO.Path.Combine(root, "json", "gameSettings.json");
    }
}

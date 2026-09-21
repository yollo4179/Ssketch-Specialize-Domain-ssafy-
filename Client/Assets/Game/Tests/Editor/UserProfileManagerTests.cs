using System;
using System.IO;
using NUnit.Framework;

public sealed class UserProfileManagerTests
{
    private string _directory;
    private string _profilePath;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(
            Path.GetTempPath(),
            "SSketch-UserProfileTests",
            Guid.NewGuid().ToString("N"));
        _profilePath = Path.Combine(_directory, "userProfils.json");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    [Test]
    public void 프로필이_없으면_초기_닉네임은_비어_있다()
    {
        UserProfileManager manager = CreateInitializedManager();

        Assert.IsFalse(manager.HasNickname);
        Assert.AreEqual(string.Empty, manager.Nickname);
    }

    [Test]
    public void 변경한_닉네임은_JSON에_저장되고_다음_초기화에서_복원된다()
    {
        UserProfileManager manager = CreateInitializedManager();

        Assert.IsTrue(manager.ChangeNickname("슥캐칭"));

        UserProfileManager restored = CreateInitializedManager();
        Assert.IsTrue(restored.HasNickname);
        Assert.AreEqual("슥캐칭", restored.Nickname);
        StringAssert.Contains("\"version\": 1", File.ReadAllText(_profilePath));
        StringAssert.Contains("\"nickname\": \"슥캐칭\"", File.ReadAllText(_profilePath));
    }

    [Test]
    public void 닉네임_변경은_검증과_변경_이벤트를_거친다()
    {
        UserProfileManager manager = CreateInitializedManager();
        int changedCount = 0;
        manager.Changed += () => changedCount++;

        Assert.Throws<ArgumentException>(() => manager.ChangeNickname(string.Empty));
        Assert.IsFalse(File.Exists(_profilePath));

        Assert.IsTrue(manager.ChangeNickname("테스터"));
        Assert.IsFalse(manager.ChangeNickname("테스터"));
        Assert.AreEqual(1, changedCount);
    }

    [Test]
    public void 읽기_전용_프로필_계약에는_변경자가_없다()
    {
        Assert.IsFalse(typeof(IReadOnlyUserProfile)
            .GetProperty(nameof(IReadOnlyUserProfile.Nickname)).CanWrite);
        Assert.IsFalse(typeof(IReadOnlyUserProfile)
            .GetProperty(nameof(IReadOnlyUserProfile.HasNickname)).CanWrite);
    }

    [Test]
    public void 손상된_JSON은_빈_프로필로_처리한다()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_profilePath, "{ not-json }");

        UserProfileManager manager = CreateInitializedManager();

        Assert.IsFalse(manager.HasNickname);
        Assert.AreEqual(string.Empty, manager.Nickname);
    }

    [Test]
    public void JSON_닉네임은_허용_문자만_남기고_앞_8자로_복원한다()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_profilePath,
            "{\"version\":1,\"nickname\":\"가!A ㄱ2나3다4라5마\"}");

        UserProfileManager manager = CreateInitializedManager();

        Assert.IsTrue(manager.HasNickname);
        Assert.AreEqual("가Aㄱ2나3다4", manager.Nickname);
        string repairedJson = File.ReadAllText(_profilePath);
        StringAssert.Contains("\"nickname\": \"가Aㄱ2나3다4\"", repairedJson);
        StringAssert.DoesNotContain("!", repairedJson);
        StringAssert.DoesNotContain("라5마", repairedJson);
    }

    [Test]
    public void 정제된_JSON_닉네임이_빈_문자열이면_저장_파일을_삭제한다()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_profilePath,
            "{\"version\":1,\"nickname\":\"! @\"}");

        UserProfileManager manager = CreateInitializedManager();

        Assert.IsFalse(manager.HasNickname);
        Assert.AreEqual(string.Empty, manager.Nickname);
        Assert.IsFalse(File.Exists(_profilePath));
    }

    [Test]
    public void 정제_결과가_비어_있지_않지만_유효하지_않으면_JSON을_수정하지_않는다()
    {
        Directory.CreateDirectory(_directory);
        const string originalJson = "{\"version\":1,\"nickname\":\"!가 @\"}";
        File.WriteAllText(_profilePath, originalJson);

        UserProfileManager manager = CreateInitializedManager();

        Assert.IsFalse(manager.HasNickname);
        Assert.AreEqual(string.Empty, manager.Nickname);
        Assert.AreEqual(originalJson, File.ReadAllText(_profilePath));
    }

    private UserProfileManager CreateInitializedManager()
    {
        UserProfileManager manager = new UserProfileManager(_profilePath);
        manager.Initialize();
        return manager;
    }
}

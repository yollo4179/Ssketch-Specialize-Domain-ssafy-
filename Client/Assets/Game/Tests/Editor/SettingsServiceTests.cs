using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class SettingsServiceTests
{
    [TestCase(0, -80f)]
    [TestCase(100, 0f)]
    public void 음량을_dB로_변환한다(int percent, float expected)
    {
        Assert.AreEqual(expected, AudioManager.ToDecibels(percent), .001f);
    }

    [Test]
    public void 감도50은_기존_기본값에_정확히_대응한다()
    {
        Assert.AreEqual(.06f, SettingsService.MapMouseSensitivity(50), .0001f);
    }

    [Test]
    public void 비속어_필터는_표시문자열만_가린다()
    {
        ProfanityWordList list = ScriptableObject.CreateInstance<ProfanityWordList>();
        var serialized = new SerializedObject(list);
        SerializedProperty words = serialized.FindProperty("_words");
        words.arraySize = 1;
        words.GetArrayElementAtIndex(0).stringValue = "나쁜말";
        serialized.ApplyModifiedPropertiesWithoutUndo();
        const string source = "여기에 나쁜말이 있어요";

        string masked = list.Mask(source);

        Assert.AreEqual("여기에 ●●●이 있어요", masked);
        Assert.AreEqual("여기에 나쁜말이 있어요", source);
        UnityEngine.Object.DestroyImmediate(list);
    }
}

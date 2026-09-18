using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>참가자 한 명의 이름, 발화 강조, 마이크 상태를 표시합니다.</summary>
public sealed class UI_RoomVoiceAccountRow : MonoBehaviour
{
    private static readonly Color WoodIdle = new Color(1f, 1f, 1f, .86f);
    private static readonly Color WoodSpeaking = new Color(1f, .96f, .74f, .98f);
    private static readonly Color WoodMuted = new Color(.86f, .8f, .7f, .72f);
    private static readonly Color Disconnected = new Color32(110, 103, 93, 255);

    private CanvasGroup _canvasGroup;
    private RawImage _woodBackground;
    private Image _speakingAccent;
    private TextMeshProUGUI _avatarDisc;
    private TextMeshProUGUI _avatarInitial;
    private TextMeshProUGUI _accountLabel;
    private Image _micHead;
    private Image _micStem;
    private Image _micBase;
    private Image _muteSlash;

    public static UI_RoomVoiceAccountRow Create(Transform parent)
    {
        GameObject rowObject = new GameObject(
            "VoiceAccountRow",
            typeof(RectTransform),
            typeof(CanvasGroup));
        RectTransform rowRect = rowObject.GetComponent<RectTransform>();
        rowRect.SetParent(parent, false);
        UI_RoomVoice.SetRect(
            rowRect,
            Vector2.zero,
            new Vector2(342f, UI_RoomVoice.AccountRowHeight));

        UI_RoomVoiceAccountRow row = rowObject.AddComponent<UI_RoomVoiceAccountRow>();
        row._canvasGroup = rowObject.GetComponent<CanvasGroup>();
        row._canvasGroup.interactable = false;
        row._canvasGroup.blocksRaycasts = false;

        GameObject woodObject = new GameObject(
            "WoodBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage));
        woodObject.transform.SetParent(rowRect, false);
        row._woodBackground = woodObject.GetComponent<RawImage>();
        row._woodBackground.texture = UI_RoomVoice.WoodTexture;
        row._woodBackground.uvRect = new Rect(0f, .2f, 1f, .58f);
        row._woodBackground.raycastTarget = false;
        UI_RoomVoice.SetRect(
            row._woodBackground.rectTransform,
            Vector2.zero,
            new Vector2(342f, UI_RoomVoice.AccountRowHeight));

        row._speakingAccent = UI_RoomVoice.CreateImage(rowRect, "SpeakingAccent");
        UI_RoomVoice.SetRect(
            row._speakingAccent.rectTransform,
            new Vector2(7f, -10f),
            new Vector2(5f, 46f));

        row._avatarDisc = UI_RoomVoice.CreateLabel(rowRect, "AvatarDisc", 54f, FontStyles.Normal);
        row._avatarDisc.text = "●";
        row._avatarDisc.alignment = TextAlignmentOptions.Center;
        UI_RoomVoice.SetRect(
            row._avatarDisc.rectTransform,
            new Vector2(17f, -5f),
            new Vector2(54f, 54f));

        row._avatarInitial = UI_RoomVoice.CreateLabel(rowRect, "AvatarInitial", 23f, FontStyles.Bold);
        row._avatarInitial.alignment = TextAlignmentOptions.Center;
        UI_RoomVoice.SetRect(
            row._avatarInitial.rectTransform,
            new Vector2(17f, -7f),
            new Vector2(54f, 54f));

        row._accountLabel = UI_RoomVoice.CreateLabel(
            rowRect,
            "AccountLabel",
            UI_RoomVoice.AccountNicknameFontSize,
            FontStyles.Bold);
        row._accountLabel.alignment = TextAlignmentOptions.MidlineLeft;
        row._accountLabel.overflowMode = TextOverflowModes.Ellipsis;
        UI_RoomVoice.SetRect(
            row._accountLabel.rectTransform,
            new Vector2(80f, -10f),
            new Vector2(185f, 45f));

        row.BuildMicrophone(rowRect);
        return row;
    }

    public void Configure(
        RoomPlayer account,
        VoiceParticipantSnapshot voice,
        bool localInputMuted)
    {
        bool connected = voice != null;
        bool muted = localInputMuted || voice?.IsMuted == true;
        bool speaking = connected && !muted && voice.IsSpeaking;

        string nickname = string.IsNullOrWhiteSpace(account.Nickname)
            ? $"Player {account.Id}"
            : account.Nickname.Trim();
        _accountLabel.text = nickname;
        _avatarInitial.text = nickname[0].ToString();

        _canvasGroup.alpha = speaking ? 1f : muted ? .7f : connected ? .85f : .65f;
        _woodBackground.color = speaking ? WoodSpeaking : muted ? WoodMuted : WoodIdle;
        _speakingAccent.color = speaking ? UI_RoomVoice.Leaf : Color.clear;
        _avatarDisc.color = speaking ? UI_RoomVoice.Leaf : UI_RoomVoice.Cream;
        _avatarInitial.color = speaking ? UI_RoomVoice.Ink : UI_RoomVoice.InkDim;
        _accountLabel.color = speaking ? UI_RoomVoice.Ink : UI_RoomVoice.InkDim;

        Color microphoneColor = !connected
            ? Disconnected
            : speaking ? UI_RoomVoice.Leaf : UI_RoomVoice.Ink;
        _micHead.color = microphoneColor;
        _micStem.color = microphoneColor;
        _micBase.color = microphoneColor;
        _muteSlash.gameObject.SetActive(muted || !connected);
        _muteSlash.color = muted ? UI_RoomVoice.Muted : Disconnected;
    }

    private void BuildMicrophone(RectTransform parent)
    {
        _micHead = UI_RoomVoice.CreateImage(parent, "MicrophoneHead");
        UI_RoomVoice.SetRect(_micHead.rectTransform, new Vector2(279f, -16f), new Vector2(12f, 23f));

        _micStem = UI_RoomVoice.CreateImage(parent, "MicrophoneStem");
        UI_RoomVoice.SetRect(_micStem.rectTransform, new Vector2(284f, -39f), new Vector2(3f, 9f));

        _micBase = UI_RoomVoice.CreateImage(parent, "MicrophoneBase");
        UI_RoomVoice.SetRect(_micBase.rectTransform, new Vector2(278f, -48f), new Vector2(15f, 3f));

        _muteSlash = UI_RoomVoice.CreateImage(parent, "MuteSlash");
        UI_RoomVoice.SetRect(_muteSlash.rectTransform, new Vector2(274f, -18f), new Vector2(4f, 39f));
        _muteSlash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -43f);
    }
}

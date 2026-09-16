using TMPro;
using UnityEngine;

/// <summary>Vivox 참가자 한 명의 계정 및 발화 상태를 표시하는 목록 컴포넌트입니다.</summary>
public sealed class UI_RoomVoiceAccountRow : MonoBehaviour
{
    private enum Texts { AccountLabel, ReadyLabel, VoiceLabel }

    private TextMeshProUGUI _accountLabel;
    private TextMeshProUGUI _readyLabel;
    private TextMeshProUGUI _voiceLabel;

    public static UI_RoomVoiceAccountRow Create(Transform parent)
    {
        GameObject rowObject = new GameObject("VoiceAccountRow", typeof(RectTransform));
        RectTransform rowRect = rowObject.GetComponent<RectTransform>();
        rowRect.SetParent(parent, false);
        UI_RoomVoice.SetRect(rowRect, Vector2.zero, new Vector2(416f, UI_RoomVoice.AccountRowHeight));

        TextMeshProUGUI accountLabel = UI_RoomVoice.CreateLabel(
            rowRect, nameof(Texts.AccountLabel), UI_RoomVoice.AccountNicknameFontSize,
            FontStyles.Normal);
        accountLabel.overflowMode = TextOverflowModes.Ellipsis;
        UI_RoomVoice.SetRect(accountLabel.rectTransform, Vector2.zero, new Vector2(195f, 38f));

        TextMeshProUGUI readyLabel = UI_RoomVoice.CreateLabel(
            rowRect, nameof(Texts.ReadyLabel), UI_RoomVoice.StandardFontSize, FontStyles.Normal);
        readyLabel.alignment = TextAlignmentOptions.MidlineRight;
        UI_RoomVoice.SetRect(readyLabel.rectTransform, new Vector2(195f, 0f), new Vector2(165f, 38f));

        TextMeshProUGUI voiceLabel = UI_RoomVoice.CreateLabel(
            rowRect, nameof(Texts.VoiceLabel), UI_RoomVoice.StandardFontSize, FontStyles.Bold);
        voiceLabel.alignment = TextAlignmentOptions.MidlineRight;
        UI_RoomVoice.SetRect(voiceLabel.rectTransform, new Vector2(360f, 0f), new Vector2(56f, 38f));

        UI_RoomVoiceAccountRow row = rowObject.AddComponent<UI_RoomVoiceAccountRow>();
        row._accountLabel = accountLabel;
        row._readyLabel = readyLabel;
        row._voiceLabel = voiceLabel;
        return row;
    }

    public void Configure(RoomPlayer account, bool isHost, VoiceParticipantSnapshot voice)
    {
        _accountLabel.text = account.Nickname;
        _readyLabel.text = isHost ? "방장" : account.IsReady ? "준비 완료" : "대기 중";
        _readyLabel.color = isHost || account.IsReady
            ? new Color(.4f, 1f, .55f) : new Color(1f, .75f, .3f);

        if (voice == null)
        {
            _voiceLabel.text = "―";
            _voiceLabel.color = new Color(.55f, .55f, .55f);
        }
        else if (voice.IsMuted)
        {
            _voiceLabel.text = "M";
            _voiceLabel.color = new Color(1f, .65f, .35f);
        }
        else if (voice.IsSpeaking)
        {
            _voiceLabel.text = "●";
            _voiceLabel.color = new Color(.4f, 1f, .55f);
        }
        else
        {
            _voiceLabel.text = "○";
            _voiceLabel.color = Color.white;
        }
    }
}

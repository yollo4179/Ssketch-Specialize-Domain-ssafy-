using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartRoomFlow : MonoBehaviour
{
    [Header("Create room")]
    [SerializeField] private GameObject _createPanel;
    [SerializeField] private TMP_InputField _createNickname;
    [SerializeField] private TMP_InputField _roomTitle;
    [SerializeField] private TMP_InputField _maximumPlayers;
    [SerializeField] private TMP_InputField _gameMode;
    [SerializeField] private Toggle _privateRoom;
    [SerializeField] private TMP_InputField _createPassword;
    [SerializeField] private TextMeshProUGUI _createStatus;
    [SerializeField] private Button _createSubmit;
    [SerializeField] private Button _createBack;

    [Header("Join room")]
    [SerializeField] private GameObject _roomPanel;
    [SerializeField] private TextMeshProUGUI _roomStatus;
    [SerializeField] private Button _refresh;
    [SerializeField] private RectTransform _roomContent;
    [SerializeField] private TextMeshProUGUI _selection;
    [SerializeField] private TMP_InputField _joinPassword;
    [SerializeField] private Button _joinSubmit;
    [SerializeField] private Button _joinBack;
    [SerializeField] private UI_StartRoomRow _roomRowPrefab;

    public GameObject CreatePanel => _createPanel;
    public TMP_InputField CreateNickname => _createNickname;
    public TMP_InputField RoomTitle => _roomTitle;
    public TMP_InputField MaximumPlayers => _maximumPlayers;
    public TMP_InputField GameMode => _gameMode;
    public Toggle PrivateRoom => _privateRoom;
    public TMP_InputField CreatePassword => _createPassword;
    public TextMeshProUGUI CreateStatus => _createStatus;
    public Button CreateSubmit => _createSubmit;
    public Button CreateBack => _createBack;
    public GameObject RoomPanel => _roomPanel;
    public TextMeshProUGUI RoomStatus => _roomStatus;
    public Button Refresh => _refresh;
    public RectTransform RoomContent => _roomContent;
    public TextMeshProUGUI Selection => _selection;
    public TMP_InputField JoinPassword => _joinPassword;
    public Button JoinSubmit => _joinSubmit;
    public Button JoinBack => _joinBack;
    public UI_StartRoomRow RoomRowPrefab => _roomRowPrefab;

    private void Awake()
    {
        if (_createPanel == null || _createNickname == null || _roomTitle == null ||
            _maximumPlayers == null || _gameMode == null || _privateRoom == null ||
            _createPassword == null || _createStatus == null || _createSubmit == null ||
            _createBack == null || _roomPanel == null || _roomStatus == null ||
            _refresh == null || _roomContent == null || _selection == null ||
            _joinPassword == null || _joinSubmit == null || _joinBack == null ||
            _roomRowPrefab == null)
            throw new MissingReferenceException("UI_StartRoomFlow 프리팹 참조가 완전하지 않습니다.");
    }
}

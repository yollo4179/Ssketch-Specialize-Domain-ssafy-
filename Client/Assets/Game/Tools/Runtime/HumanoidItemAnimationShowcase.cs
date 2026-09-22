using UnityEngine;

/// <summary>Preview the implemented item roster on all five in-game Humanoid visuals.</summary>
public sealed class HumanoidItemAnimationShowcase : MonoBehaviour
{
    private enum PreviewPose { Idle, Walk, Attack }

    [SerializeField] private Animator[] _actors;
    [SerializeField] private Transform[] _rightHands;
    [SerializeField] private Quaternion[] _itemGripCorrections;
    [SerializeField] private GameObject[] _displayRoots;
    [SerializeField] private string[] _skinNames;
    [SerializeField] private WeaponCatalog _weapons;
    [SerializeField] private CharacterModeCatalog _modes;
    [SerializeField] private Camera _previewCamera;

    private RuntimeAnimatorController[] _defaults;
    private GameObject[] _itemModels;
    private int _selectedItem;
    private int _focusedSkin = -1;
    private PreviewPose _pose;
    private bool _autoTour;
    private float _nextTour;

    private static readonly int HasItem = Animator.StringToHash("HasItem");
    private static readonly int WalkSpeed = Animator.StringToHash("WalkSpeedMultiplier");

    public void Configure(Animator[] actors, Transform[] rightHands, Quaternion[] itemGripCorrections,
        GameObject[] displayRoots, string[] skinNames, WeaponCatalog weapons,
        CharacterModeCatalog modes, Camera previewCamera)
    {
        _actors = actors;
        _rightHands = rightHands;
        _itemGripCorrections = itemGripCorrections;
        _displayRoots = displayRoots;
        _skinNames = skinNames;
        _weapons = weapons;
        _modes = modes;
        _previewCamera = previewCamera;
    }

    private void Start()
    {
        int expected = (int)NightItemEquipmentBinder.ImplementedItemCount;
        // Scenes saved before the grip field was added still contain the five Humanoid actors.
        if (_itemGripCorrections == null || _itemGripCorrections.Length != 5)
        {
            _itemGripCorrections = new Quaternion[5];
            for (int i = 0; i < _itemGripCorrections.Length; i++)
                _itemGripCorrections[i] = Quaternion.Euler(0f, 0f, 180f);
        }
        if (_actors == null || _actors.Length != 5 || _rightHands == null ||
            _rightHands.Length != 5 || _weapons == null || _weapons.Count < expected)
        {
            Debug.LogError("[HumanoidItemShowcase] Missing players or implemented weapon definitions.", this);
            enabled = false;
            return;
        }

        _defaults = new RuntimeAnimatorController[_actors.Length];
        _itemModels = new GameObject[_actors.Length];
        for (int i = 0; i < _actors.Length; i++)
        {
            _defaults[i] = _actors[i].runtimeAnimatorController;
            _actors[i].applyRootMotion = false;
            _actors[i].cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        ApplySelection();
    }

    private void Update()
    {
        if (!_autoTour || Time.time < _nextTour) return;
        _selectedItem = (_selectedItem + 1) % (int)NightItemEquipmentBinder.ImplementedItemCount;
        _pose = PreviewPose.Attack;
        ApplySelection();
        _nextTour = Time.time + 3f;
    }

    private void LateUpdate()
    {
        if (_previewCamera == null || _actors == null) return;
        float x = _focusedSkin < 0 ? 0f : _displayRoots[_focusedSkin].transform.position.x;
        float z = _focusedSkin < 0 ? 11f : 4.5f;
        _previewCamera.transform.position = Vector3.Lerp(_previewCamera.transform.position,
            new Vector3(x, 2.1f, z), Time.deltaTime * 5f);
        _previewCamera.transform.LookAt(new Vector3(x, 1.05f, 0f));
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        if (_weapons == null || _actors == null) return;
        GUILayout.BeginArea(new Rect(16, 16, 410, Screen.height - 32), GUI.skin.box);
        GUILayout.Label("구현 아이템 × Humanoid 플레이어 5종");
        GUILayout.Label("캐릭터");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("전체")) Focus(-1);
        for (int i = 0; i < _actors.Length; i++)
        {
            int index = i;
            if (GUILayout.Button(_skinNames[i])) Focus(index);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("아이템 (현재 게임에 구현된 7종)");
        for (int i = 0; i < (int)NightItemEquipmentBinder.ImplementedItemCount; i++)
        {
            WeaponDefinition weapon = _weapons.Get(i);
            if (weapon == null) continue;
            int index = i;
            string label = (i == _selectedItem ? "▶ " : "   ") + weapon.DisplayName;
            if (GUILayout.Button(label)) { _autoTour = false; _selectedItem = index; ApplySelection(); }
        }

        GUILayout.Space(8);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("대기")) SelectPose(PreviewPose.Idle);
        if (GUILayout.Button("이동")) SelectPose(PreviewPose.Walk);
        if (GUILayout.Button("공격")) SelectPose(PreviewPose.Attack);
        GUILayout.EndHorizontal();
        if (GUILayout.Button(_autoTour ? "자동 순회 중지" : "7종 공격 자동 순회"))
        {
            _autoTour = !_autoTour;
            _nextTour = Time.time + 3f;
        }

        WeaponDefinition selected = _weapons.Get(_selectedItem);
        if (selected != null)
        {
            bool mapped = _modes != null && _modes.TryGet(selected.LegacyPickupId, out _);
            GUILayout.Space(8);
            GUILayout.Label("현재: " + selected.DisplayName + " / " + _pose);
            GUILayout.Label(mapped ? "전용 공격 Controller 연결됨" : "전용 공격 Controller 없음: 기본 자세로 표시");
            if (selected.Model == null) GUILayout.Label("아이템 모델 없음: 임시 형상 표시");
        }
        GUILayout.EndArea();
    }

    private void Focus(int index)
    {
        _focusedSkin = index;
        for (int i = 0; i < _displayRoots.Length; i++)
            _displayRoots[i].SetActive(index < 0 || i == index);
    }

    private void SelectPose(PreviewPose pose)
    {
        _autoTour = false;
        _pose = pose;
        ApplySelection();
    }

    private void ApplySelection()
    {
        WeaponDefinition weapon = _weapons.Get(_selectedItem);
        if (weapon == null) return;
        CharacterModeDefinition definition = null;
        bool hasMode = _modes != null && _modes.TryGet(weapon.LegacyPickupId,
            out definition);

        for (int i = 0; i < _actors.Length; i++)
        {
            Animator animator = _actors[i];
            RuntimeAnimatorController modeController = hasMode
                ? definition.ResolveController(_defaults[i]) : null;
            bool mapped = modeController != null;
            animator.runtimeAnimatorController = mapped ? modeController : _defaults[i];
            animator.Rebind();
            animator.Update(0f);
            animator.SetFloat(WalkSpeed, 1f);
            animator.SetBool(HasItem, !mapped);

            int upper = animator.GetLayerIndex("UpperBody");
            if (upper >= 0) animator.SetLayerWeight(upper, mapped ? 0f : 1f);
            string state = _pose == PreviewPose.Walk ? "Base Layer.Walk" : "Base Layer.Idle";
            animator.Play(state, 0, 0f);
            if (_pose == PreviewPose.Attack && mapped &&
                animator.HasState(0, Animator.StringToHash("Base Layer.BasicAttack")))
                animator.Play("Base Layer.BasicAttack", 0, 0f);

            if (_itemModels[i] != null) Destroy(_itemModels[i]);
            _itemModels[i] = CreateItemVisual(_rightHands[i], _itemGripCorrections[i], weapon);
        }
    }

    private static GameObject CreateItemVisual(Transform hand, Quaternion gripCorrection,
        WeaponDefinition weapon)
    {
        if (hand == null) return null;
        bool melee = weapon.Behavior == eWeaponBehavior.Melee;
        GameObject socket = new GameObject("Showcase Item Socket");
        socket.transform.SetParent(hand, false);
        socket.transform.localPosition = melee ? new Vector3(0f, 0f, -0.04f) : Vector3.zero;
        socket.transform.localRotation = Quaternion.Euler(melee ? -112f : -90f, -30f, 0f) *
            gripCorrection;

        GameObject model = weapon.Model != null
            ? Instantiate(weapon.Model, socket.transform)
            : GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (weapon.Model == null)
        {
            model.name = "Missing item model placeholder";
            model.transform.SetParent(socket.transform, false);
            model.transform.localScale = weapon.PlaceholderSize;
        }
        else WeaponModelBuilder.ApplyPose(model.transform, weapon);

        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (MonoBehaviour behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        return socket;
    }
}

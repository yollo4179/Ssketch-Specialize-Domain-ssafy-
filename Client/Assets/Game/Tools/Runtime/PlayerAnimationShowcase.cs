using UnityEngine;

/// <summary>플레이어 외형과 실제 Animator Controller를 한 씬에서 비교하는 독립 실행 미리보기입니다.</summary>
public sealed class PlayerAnimationShowcase : MonoBehaviour
{
    private enum PreviewMode { Default, Bat, Gun }
    private enum PreviewPose { Idle, Walk, PickUp, Carry, Draw, HoldItem, Attack, Stunned }

    [SerializeField] private Animator[] _actors;
    [SerializeField] private GameObject[] _skinRoots;
    [SerializeField] private string[] _skinNames;
    [SerializeField] private PlayerAnimationConfig _animationConfig;
    [SerializeField] private Camera _previewCamera;

    private RuntimeAnimatorController[] _defaultControllers;
    private PlayerAnimatorDriver[] _drivers;
    private PreviewMode _mode;
    private PreviewPose _pose;
    private int _focusedSkin = -1;
    private bool _autoTour;
    private int _tourStep;
    private float _nextTourTime;
    private float _pickUpEndsAt;
    private string _status = "대기 중";

    private static readonly int Carrying = Animator.StringToHash("IsCarrying");
    private static readonly int Drawing = Animator.StringToHash("IsDrawing");
    private static readonly int HasItem = Animator.StringToHash("HasItem");
    private static readonly int PickUp = Animator.StringToHash("OnPickUp");

    public void Configure(Animator[] actors, GameObject[] skinRoots, string[] skinNames,
        PlayerAnimationConfig animationConfig, Camera previewCamera)
    {
        _actors = actors;
        _skinRoots = skinRoots;
        _skinNames = skinNames;
        _animationConfig = animationConfig;
        _previewCamera = previewCamera;
    }

    private void Start()
    {
        if (_actors == null || _actors.Length == 0 || _animationConfig == null)
        {
            Debug.LogError("[PlayerAnimationShowcase] Animator 또는 PlayerAnimationConfig가 없습니다.", this);
            enabled = false;
            return;
        }

        _defaultControllers = new RuntimeAnimatorController[_actors.Length];
        _drivers = new PlayerAnimatorDriver[_actors.Length];
        for (int i = 0; i < _actors.Length; i++)
        {
            Animator actor = _actors[i];
            if (actor == null) continue;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _defaultControllers[i] = actor.runtimeAnimatorController;
            _drivers[i] = actor.gameObject.AddComponent<PlayerAnimatorDriver>();
            _drivers[i].Configure(actor, _animationConfig);
        }

        ApplyPreview();
    }

    private void Update()
    {
        if (_pose == PreviewPose.PickUp && _pickUpEndsAt > 0f && Time.time >= _pickUpEndsAt)
        {
            _pickUpEndsAt = 0f;
            foreach (Animator actor in _actors)
            {
                if (actor == null || !actor.gameObject.activeInHierarchy) continue;
                int layer = actor.GetLayerIndex("UpperBody");
                if (layer >= 0) actor.SetLayerWeight(layer, 0f);
            }
        }
        if (!_autoTour || Time.time < _nextTourTime) return;
        AdvanceTour();
    }

    private void LateUpdate()
    {
        if (_previewCamera == null || _actors == null) return;
        float x = _focusedSkin < 0 || _focusedSkin >= _actors.Length || _actors[_focusedSkin] == null
            ? 0f : _actors[_focusedSkin].transform.position.x;
        float z = _focusedSkin < 0 ? 11f : 4.5f;
        Vector3 targetPosition = new Vector3(x, 2.1f, z);
        _previewCamera.transform.position = Vector3.Lerp(
            _previewCamera.transform.position, targetPosition, Time.deltaTime * 5f);
        _previewCamera.transform.LookAt(new Vector3(x, 1.05f, 0f));
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        GUILayout.BeginArea(new Rect(16, 16, 390, Screen.height - 32), GUI.skin.box);
        GUILayout.Label("플레이어 애니메이션 미리보기");
        GUILayout.Label("스킨을 바꾸거나 5종을 동시에 비교할 수 있습니다.");
        GUILayout.Space(8);

        GUILayout.Label("스킨 선택");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("전체")) FocusSkin(-1);
        for (int i = 0; i < _actors.Length; i++)
        {
            int index = i;
            string label = _skinNames != null && i < _skinNames.Length ? _skinNames[i] : (i + 1).ToString();
            if (GUILayout.Button(label)) FocusSkin(index);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("장착 모드");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("기본")) SelectMode(PreviewMode.Default);
        if (GUILayout.Button("방망이")) SelectMode(PreviewMode.Bat);
        if (GUILayout.Button("권총")) SelectMode(PreviewMode.Gun);
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("동작");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("대기")) SelectPose(PreviewPose.Idle);
        if (GUILayout.Button("걷기")) SelectPose(PreviewPose.Walk);
        if (GUILayout.Button("집기")) SelectPose(PreviewPose.PickUp);
        if (GUILayout.Button("그림 들기")) SelectPose(PreviewPose.Carry);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("그리기")) SelectPose(PreviewPose.Draw);
        if (GUILayout.Button("아이템 들기")) SelectPose(PreviewPose.HoldItem);
        if (GUILayout.Button("공격")) SelectPose(PreviewPose.Attack);
        if (GUILayout.Button("피격·기절")) SelectPose(PreviewPose.Stunned);
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        if (GUILayout.Button(_autoTour ? "자동 순회 중지" : "모든 동작 자동 순회"))
        {
            _autoTour = !_autoTour;
            if (_autoTour) { _tourStep = -1; AdvanceTour(); }
        }
        GUILayout.Space(8);
        GUILayout.Label($"현재: {_status}");
        GUILayout.Label("기본 컨트롤러에는 점프·달리기·맨손 공격 전용 모션이 없습니다.");
        GUILayout.EndArea();
    }

    private void SelectMode(PreviewMode mode)
    {
        _autoTour = false;
        _mode = mode;
        ApplyPreview();
    }

    private void FocusSkin(int index)
    {
        _focusedSkin = index;
        if (_skinRoots == null) return;
        for (int i = 0; i < _skinRoots.Length; i++)
            if (_skinRoots[i] != null) _skinRoots[i].SetActive(index < 0 || i == index);
        ApplyPreview();
    }

    private void SelectPose(PreviewPose pose)
    {
        _autoTour = false;
        _pose = pose;
        ApplyPreview();
    }

    private void AdvanceTour()
    {
        _tourStep = (_tourStep + 1) % 11;
        _mode = _tourStep == 6 || _tourStep == 7 ? PreviewMode.Bat
            : _tourStep == 8 || _tourStep == 9 ? PreviewMode.Gun : PreviewMode.Default;
        _pose = _tourStep == 0 || _tourStep == 6 || _tourStep == 8 ? PreviewPose.Idle
            : _tourStep == 1 ? PreviewPose.Walk
            : _tourStep == 2 ? PreviewPose.PickUp
            : _tourStep == 3 ? PreviewPose.Carry
            : _tourStep == 4 ? PreviewPose.Draw
            : _tourStep == 5 ? PreviewPose.HoldItem
            : _tourStep == 10 ? PreviewPose.Stunned : PreviewPose.Attack;
        ApplyPreview();
        _nextTourTime = Time.time + (_pose == PreviewPose.Stunned ? 3.5f : 2.5f);
    }

    private void ApplyPreview()
    {
        if (_drivers == null) return;
        _pickUpEndsAt = _pose == PreviewPose.PickUp ? Time.time + 0.55f : 0f;
        for (int i = 0; i < _actors.Length; i++)
        {
            Animator actor = _actors[i];
            PlayerAnimatorDriver driver = _drivers[i];
            if (actor == null || driver == null || !actor.gameObject.activeInHierarchy) continue;

            driver.SetStunned(false);
            RuntimeAnimatorController controller = ResolveController(i);
            if (actor.runtimeAnimatorController != controller)
            {
                actor.runtimeAnimatorController = controller;
                driver.RefreshAnimatorController();
            }

            actor.Rebind();
            actor.Update(0f);
            actor.SetBool(Carrying, false);
            actor.SetBool(Drawing, false);
            actor.SetBool(HasItem, false);
            actor.ResetTrigger(PickUp);
            // 실제 플레이어의 LocomotionAnimatorSync는 이동 속도로 이 값을 채웁니다.
            // 쇼케이스에는 모터가 없으므로 걷기 클립이 멈추지 않도록 직접 지정합니다.
            actor.SetFloat("WalkSpeedMultiplier", 1f);
            driver.SetMovement(Vector2.zero, false);

            int upperLayer = actor.GetLayerIndex("UpperBody");
            if (upperLayer >= 0) actor.SetLayerWeight(upperLayer, 0f);

            if (_pose == PreviewPose.Walk)
            {
                driver.SetMovement(Vector2.up, false);
                actor.Play("Base Layer.Walk", 0, 0f);
            }
            else
            {
                actor.Play("Base Layer.Idle", 0, 0f);
            }

            if (_pose == PreviewPose.Carry) actor.SetBool(Carrying, true);
            if (_pose == PreviewPose.Draw) actor.SetBool(Drawing, true);
            if (_pose == PreviewPose.HoldItem) actor.SetBool(HasItem, true);

            if (upperLayer >= 0 && _pose >= PreviewPose.PickUp && _pose <= PreviewPose.HoldItem)
            {
                actor.SetLayerWeight(upperLayer, 1f);
                if (_pose == PreviewPose.PickUp) actor.SetTrigger(PickUp);
                actor.Play("UpperBody." + _pose, upperLayer, 0f);
            }

            if (_pose == PreviewPose.Attack && _mode != PreviewMode.Default)
            {
                driver.TriggerBasicAttack();
                actor.Play("Base Layer.BasicAttack", 0, 0f);
            }
            if (_pose == PreviewPose.Stunned) driver.SetStunned(true);
        }

        _status = _mode + " / " + _pose;
        if (_pose == PreviewPose.Attack && _mode == PreviewMode.Default)
            _status += " — 기본 컨트롤러에 공격 상태가 없습니다";
    }

    private RuntimeAnimatorController ResolveController(int index)
    {
        RuntimeAnimatorController original = _defaultControllers[index];
        if (_mode == PreviewMode.Default || _animationConfig.CharacterModeCatalog == null)
            return original;

        ePrefabId item = _mode == PreviewMode.Bat ? ePrefabId.PICKUP_CLUB : ePrefabId.PICKUP_PISTOL;
        return _animationConfig.CharacterModeCatalog.TryGet(item, out CharacterModeDefinition definition)
            ? definition.ResolveController(original) ?? original : original;
    }
}

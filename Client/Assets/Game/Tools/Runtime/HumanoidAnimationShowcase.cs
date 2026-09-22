using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>하나의 Humanoid 클립을 다섯 플레이어 Avatar에 동시에 재생하는 독립 미리보기.</summary>
public sealed class HumanoidAnimationShowcase : MonoBehaviour
{
    [SerializeField] private Animator[] _actors;
    [SerializeField] private GameObject[] _skinRoots;
    [SerializeField] private string[] _skinNames;
    [SerializeField] private AnimationClip[] _clips;
    [SerializeField] private string[] _clipNames;
    [SerializeField] private Camera _previewCamera;

    private PlayableGraph _graph;
    private AnimationClipPlayable[] _playables;
    private int _focusedSkin = -1;
    private int _selectedClip;
    private bool _autoTour;
    private float _nextClipTime;

    public void Configure(Animator[] actors, GameObject[] skinRoots, string[] skinNames,
        AnimationClip[] clips, string[] clipNames, Camera previewCamera)
    {
        _actors = actors;
        _skinRoots = skinRoots;
        _skinNames = skinNames;
        _clips = clips;
        _clipNames = clipNames;
        _previewCamera = previewCamera;
    }

    private void Start()
    {
        if (_actors == null || _actors.Length != 5 || _clips == null || _clips.Length == 0)
        {
            Debug.LogError("[HumanoidAnimationShowcase] 캐릭터 또는 클립 참조가 없습니다.", this);
            enabled = false;
            return;
        }

        foreach (Animator actor in _actors)
        {
            if (actor == null || actor.avatar == null || !actor.avatar.isValid || !actor.avatar.isHuman)
            {
                Debug.LogError("[HumanoidAnimationShowcase] 유효한 Humanoid Avatar가 없는 프리팹입니다.", this);
                enabled = false;
                return;
            }
            actor.applyRootMotion = false;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            actor.runtimeAnimatorController = null;
        }

        PlayClip(0);
    }

    private void Update()
    {
        if (_playables != null && !ShouldLoop(_selectedClip))
        {
            double end = _clips[_selectedClip].length;
            foreach (AnimationClipPlayable playable in _playables)
            {
                if (!playable.IsValid() || playable.GetTime() < end) continue;
                playable.SetTime(end);
                playable.SetSpeed(0d);
            }
        }

        if (!_autoTour || Time.time < _nextClipTime) return;
        PlayClip((_selectedClip + 1) % _clips.Length);
    }

    private void LateUpdate()
    {
        if (_previewCamera == null || _actors == null) return;
        float x = _focusedSkin < 0 || _focusedSkin >= _actors.Length
            ? 0f : _actors[_focusedSkin].transform.position.x;
        float z = _focusedSkin < 0 ? 11f : 4.5f;
        _previewCamera.transform.position = Vector3.Lerp(_previewCamera.transform.position,
            new Vector3(x, 2.1f, z), Time.deltaTime * 5f);
        _previewCamera.transform.LookAt(new Vector3(x, 1.05f, 0f));
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        GUILayout.BeginArea(new Rect(16, 16, 395, Screen.height - 32), GUI.skin.box);
        GUILayout.Label("Humanoid 공용 애니메이션 쇼케이스");
        GUILayout.Label("같은 클립을 5종 Avatar에 동시에 적용합니다.");
        GUILayout.Space(8);

        GUILayout.Label("스킨 선택");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("전체")) FocusSkin(-1);
        for (int i = 0; i < _actors.Length; i++)
        {
            int index = i;
            if (GUILayout.Button(_skinNames[i])) FocusSkin(index);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("공용 애니메이션 클립");
        for (int i = 0; i < _clips.Length; i += 2)
        {
            GUILayout.BeginHorizontal();
            int left = i;
            if (GUILayout.Button(_clipNames[left])) SelectClip(left);
            if (i + 1 < _clips.Length)
            {
                int right = i + 1;
                if (GUILayout.Button(_clipNames[right])) SelectClip(right);
            }
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8);
        if (GUILayout.Button(_autoTour ? "자동 순회 중지" : "전체 클립 자동 순회"))
        {
            _autoTour = !_autoTour;
            if (_autoTour) _nextClipTime = Time.time + ClipViewSeconds(_clips[_selectedClip]);
        }
        GUILayout.Label("현재: " + _clipNames[_selectedClip] +
            (ShouldLoop(_selectedClip) ? " (반복)" : " (1회 후 정지)"));
        GUILayout.EndArea();
    }

    private void FocusSkin(int index)
    {
        _focusedSkin = index;
        for (int i = 0; i < _skinRoots.Length; i++)
            if (_skinRoots[i] != null) _skinRoots[i].SetActive(index < 0 || index == i);
    }

    private void SelectClip(int index)
    {
        _autoTour = false;
        PlayClip(index);
    }

    private void PlayClip(int index)
    {
        StopGraph();
        _selectedClip = index;
        AnimationClip clip = _clips[index];
        _graph = PlayableGraph.Create("HumanoidShowcase_" + clip.name);
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        _playables = new AnimationClipPlayable[_actors.Length];

        for (int i = 0; i < _actors.Length; i++)
        {
            _actors[i].Rebind();
            AnimationClipPlayable playable = AnimationClipPlayable.Create(_graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetApplyPlayableIK(false);
            _playables[i] = playable;
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(
                _graph, "Skin_" + i, _actors[i]);
            output.SetSourcePlayable(playable);
        }
        _graph.Play();
        _nextClipTime = Time.time + ClipViewSeconds(clip);
    }

    private static float ClipViewSeconds(AnimationClip clip)
    {
        return Mathf.Clamp(clip.length + 0.6f, 2.5f, 7f);
    }

    private bool ShouldLoop(int index)
    {
        // 피격·기절 에셋이 Loop로 저장되어 있어도 실제 플레이어처럼 마지막 자세에서 멈춥니다.
        AnimationClip clip = _clips[index];
        return clip.isLooping && clip.name != "DefendGetHit" && clip.name != "Dizzy";
    }

    private void OnDisable() => StopGraph();
    private void OnDestroy() => StopGraph();

    private void StopGraph()
    {
        if (_graph.IsValid()) _graph.Destroy();
        _playables = null;
    }
}

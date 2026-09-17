using System.Collections.Generic;
using UnityEngine;

/// <summary>Visual wall layout. The ledger/network still owns the secured house.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(House))]
public sealed class HousePaintingDisplay : MonoBehaviour
{
    [SerializeField] private Transform[] _slots = new Transform[0];
    private House _house;
    private float _nextRefresh;

    // Also reconcile removals and replayed snapshots, irrespective of arrival order.
    private void LateUpdate()
    {
        if (Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + .25f;
        RefreshLayout();
    }

    public bool RefreshLayout()
    {
        if (_slots.Length == 0) return false;
        foreach (Transform slot in _slots) if (slot == null) return false;
        if (_house == null) _house = GetComponent<House>();
        if (_house.HouseId == PaintingActors.None) return false;

        var paintings = new List<Painting>();
        foreach (Painting painting in FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            PaintingRecord record = painting.Record;
            if (painting.IsArchived || painting.HasPresentationOverride || record == null ||
                record.State != ePaintingState.InHome || record.LastSecuredHouseId != _house.HouseId)
                continue;
            if (record.CreatorActorId == _house.HouseId)
            {
                _house.ApplyConfirmedEaselPainting(painting);
                continue;
            }
            paintings.Add(painting);
        }
        // A round has one painting per creator. Local ledger IDs/Unity instance IDs
        // are deliberately excluded: they can differ between connected clients.
        paintings.Sort((a, b) =>
        {
            int round = a.RoundNumber.CompareTo(b.RoundNumber);
            return round != 0 ? round : a.Record.CreatorActorId.CompareTo(b.Record.CreatorActorId);
        });
        if (paintings.Count > _slots.Length)
        {
            LogPrinter.LogError("[HousePaintingDisplay] Add wall slots for the increased painting capacity.", this);
            return true;
        }
        int roundNumber = paintings.Count == 0 ? 0 : paintings[0].RoundNumber;
        int[] order = SlotOrder(_slots.Length, _house.HouseId, roundNumber);
        for (int i = 0; i < paintings.Count; i++)
        {
            Transform slot = _slots[order[i]];
            Painting painting = paintings[i];
            if ((painting.transform.position - slot.position).sqrMagnitude > .000001f ||
                Quaternion.Angle(painting.transform.rotation, slot.rotation) > .01f ||
                !painting.GetComponent<Rigidbody>().isKinematic)
                painting.ApplyConfirmedPlacement(slot);
        }
        return true;
    }

    // Explicit PRNG, independent of Unity's global random state and runtime version.
    public static int[] SlotOrder(int count, uint houseId, int roundNumber)
    {
        int[] order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        uint seed = unchecked(houseId * 747796405u + (uint)roundNumber * 2891336453u + 277803737u);
        for (int i = count - 1; i > 0; i--)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            int j = (int)(seed % (uint)(i + 1));
            int previous = order[i];
            order[i] = order[j];
            order[j] = previous;
        }
        return order;
    }
}

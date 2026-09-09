using System;
using System.Collections.Generic;

/// <summary>
/// 플레이어 개인 인벤토리의 논리 상태입니다. 월드 오브젝트의 실제 소유/물리 상태는
/// Host commit이 확정하며, 이 클래스는 확정된 entity id 목록과 현재 선택만 보관합니다.
/// </summary>
public sealed class PlayerInventoryContainer
{
    public enum Category : byte
    {
        Weapon = 0,
        Painting = 1
    }

    private readonly List<uint> _weapons = new();
    private readonly List<uint> _paintings = new();

    public IReadOnlyList<uint> Weapons => _weapons;
    public IReadOnlyList<uint> Paintings => _paintings;

    /// <summary>인벤토리 목록 또는 현재 선택 상태가 실제로 바뀐 뒤 발생합니다.</summary>
    public event Action Changed;

    /// <summary>현재 손에 표시·사용할 무기 entity id입니다. 0은 맨손입니다.</summary>
    public uint SelectedWeaponEntityIdentifier { get; private set; }

    /// <summary>현재 운반 중인 그림 entity id입니다. 0은 운반하지 않음입니다.</summary>
    public uint CarriedPaintingEntityIdentifier { get; private set; }

    public bool Contains(Category category, uint entityIdentifier)
    {
        return entityIdentifier != 0 && GetItems(category).Contains(entityIdentifier);
    }

    public bool Add(Category category, uint entityIdentifier)
    {
        if (entityIdentifier == 0 || Contains(category, entityIdentifier))
        {
            return false;
        }

        GetItems(category).Add(entityIdentifier);
        NotifyChanged();
        return true;
    }

    public bool Remove(Category category, uint entityIdentifier)
    {
        if (entityIdentifier == 0 || !GetItems(category).Remove(entityIdentifier))
        {
            return false;
        }

        if (category == Category.Weapon && SelectedWeaponEntityIdentifier == entityIdentifier)
        {
            SelectedWeaponEntityIdentifier = 0;
        }
        else if (category == Category.Painting && CarriedPaintingEntityIdentifier == entityIdentifier)
        {
            CarriedPaintingEntityIdentifier = 0;
        }

        NotifyChanged();
        return true;
    }

    public bool SelectWeapon(uint entityIdentifier)
    {
        if (entityIdentifier != 0 && !_weapons.Contains(entityIdentifier))
        {
            return false;
        }

        if (SelectedWeaponEntityIdentifier != entityIdentifier)
        {
            SelectedWeaponEntityIdentifier = entityIdentifier;
            NotifyChanged();
        }

        return true;
    }

    public bool SetCarriedPainting(uint entityIdentifier)
    {
        if (entityIdentifier != 0 && !_paintings.Contains(entityIdentifier))
        {
            return false;
        }

        if (CarriedPaintingEntityIdentifier != entityIdentifier)
        {
            CarriedPaintingEntityIdentifier = entityIdentifier;
            NotifyChanged();
        }

        return true;
    }

    /// <summary>baseline이나 원자 commit을 적용할 때만 사용합니다.</summary>
    public bool Apply(
        IEnumerable<uint> weapons,
        IEnumerable<uint> paintings,
        uint selectedWeaponEntityIdentifier,
        uint carriedPaintingEntityIdentifier)
    {
        if (weapons == null || paintings == null)
        {
            return false;
        }

        List<uint> nextWeapons = MakeDistinctList(weapons);
        List<uint> nextPaintings = MakeDistinctList(paintings);
        if ((selectedWeaponEntityIdentifier != 0 && !nextWeapons.Contains(selectedWeaponEntityIdentifier)) ||
            (carriedPaintingEntityIdentifier != 0 && !nextPaintings.Contains(carriedPaintingEntityIdentifier)))
        {
            return false;
        }

        _weapons.Clear();
        _weapons.AddRange(nextWeapons);
        _paintings.Clear();
        _paintings.AddRange(nextPaintings);
        SelectedWeaponEntityIdentifier = selectedWeaponEntityIdentifier;
        CarriedPaintingEntityIdentifier = carriedPaintingEntityIdentifier;
        NotifyChanged();
        return true;
    }

    private List<uint> GetItems(Category category)
    {
        return category == Category.Weapon ? _weapons : _paintings;
    }

    private static List<uint> MakeDistinctList(IEnumerable<uint> source)
    {
        List<uint> result = new();
        foreach (uint entityIdentifier in source)
        {
            if (entityIdentifier != 0 && !result.Contains(entityIdentifier))
            {
                result.Add(entityIdentifier);
            }
        }

        return result;
    }

    private void NotifyChanged()
    {
        Changed?.Invoke();
    }
}

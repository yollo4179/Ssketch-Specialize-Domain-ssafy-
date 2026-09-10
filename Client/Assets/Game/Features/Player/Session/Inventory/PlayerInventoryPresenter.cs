using System;
using System.Collections.Generic;

/// <summary>
/// 로컬 인벤토리 데이터를 UI 표현과 분리해 연결합니다.
/// 실제 Unity HUD는 <see cref="IPlayerInventoryView"/>만 구현하면 됩니다.
/// </summary>
public sealed class PlayerInventoryPresenter : IDisposable
{
    private readonly PlayerInventoryContainer _inventory;
    private readonly IPlayerInventoryView _view;
    private bool _disposed;

    public PlayerInventoryPresenter(PlayerInventoryContainer inventory, IPlayerInventoryView view)
    {
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _view = view ?? throw new ArgumentNullException(nameof(view));

        _inventory.Changed += Refresh;
        Refresh();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _inventory.Changed -= Refresh;
        _disposed = true;
    }

    private void Refresh()
    {
        _view.Render(new PlayerInventorySnapshot(
            _inventory.Weapons,
            _inventory.Paintings,
            _inventory.SelectedWeaponEntityIdentifier,
            _inventory.CarriedPaintingEntityIdentifier));
    }
}

public interface IPlayerInventoryView
{
    void Render(PlayerInventorySnapshot snapshot);
}

/// <summary>UI 한 번의 갱신에 필요한 로컬 인벤토리 읽기 전용 사본입니다.</summary>
public sealed class PlayerInventorySnapshot
{
    public PlayerInventorySnapshot(
        IReadOnlyList<uint> weapons,
        IReadOnlyList<uint> paintings,
        uint selectedWeaponEntityIdentifier,
        uint carriedPaintingEntityIdentifier)
    {
        Weapons = Copy(weapons);
        Paintings = Copy(paintings);
        SelectedWeaponEntityIdentifier = selectedWeaponEntityIdentifier;
        CarriedPaintingEntityIdentifier = carriedPaintingEntityIdentifier;
    }

    public uint[] Weapons { get; }
    public uint[] Paintings { get; }
    public uint SelectedWeaponEntityIdentifier { get; }
    public uint CarriedPaintingEntityIdentifier { get; }

    private static uint[] Copy(IReadOnlyList<uint> source)
    {
        uint[] copy = new uint[source.Count];
        for (int index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}

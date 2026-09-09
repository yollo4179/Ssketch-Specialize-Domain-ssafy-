using NUnit.Framework;

public sealed class PlayerInventoryContainerTests
{
    [Test]
    public void 선택한_무기는_무기_컨테이너에_있어야_한다()
    {
        PlayerInventoryContainer inventory = new();

        Assert.IsTrue(inventory.Add(PlayerInventoryContainer.Category.Weapon, 101));
        Assert.IsFalse(inventory.SelectWeapon(999));
        Assert.IsTrue(inventory.SelectWeapon(101));

        Assert.AreEqual(101u, inventory.SelectedWeaponEntityIdentifier);
    }

    [Test]
    public void 선택한_무기를_제거하면_맨손으로_전환한다()
    {
        PlayerInventoryContainer inventory = new();
        inventory.Add(PlayerInventoryContainer.Category.Weapon, 101);
        inventory.SelectWeapon(101);

        Assert.IsTrue(inventory.Remove(PlayerInventoryContainer.Category.Weapon, 101));

        Assert.AreEqual(0u, inventory.SelectedWeaponEntityIdentifier);
        Assert.AreEqual(0, inventory.Weapons.Count);
    }

    [Test]
    public void 그림과_무기는_서로_다른_컨테이너로_관리한다()
    {
        PlayerInventoryContainer inventory = new();
        inventory.Add(PlayerInventoryContainer.Category.Weapon, 101);
        inventory.Add(PlayerInventoryContainer.Category.Painting, 201);

        Assert.IsTrue(inventory.SelectWeapon(101));
        Assert.IsTrue(inventory.SetCarriedPainting(201));

        Assert.AreEqual(101u, inventory.SelectedWeaponEntityIdentifier);
        Assert.AreEqual(201u, inventory.CarriedPaintingEntityIdentifier);
    }

    [Test]
    public void 잘못된_확정_상태는_기존_인벤토리를_부분_변경하지_않는다()
    {
        PlayerInventoryContainer inventory = new();
        inventory.Add(PlayerInventoryContainer.Category.Weapon, 101);
        inventory.SelectWeapon(101);

        Assert.IsFalse(inventory.Apply(
            new uint[] { 102 },
            new uint[] { 201 },
            selectedWeaponEntityIdentifier: 101,
            carriedPaintingEntityIdentifier: 201));

        Assert.AreEqual(1, inventory.Weapons.Count);
        Assert.AreEqual(101u, inventory.SelectedWeaponEntityIdentifier);
        Assert.AreEqual(0, inventory.Paintings.Count);
    }

    [Test]
    public void InventoryChanges_AreReflectedByTheView()
    {
        PlayerInventoryContainer inventory = new();
        RecordingInventoryView view = new();
        using PlayerInventoryPresenter presenter = new(inventory, view);

        inventory.Add(PlayerInventoryContainer.Category.Weapon, 101);
        inventory.SelectWeapon(101);

        Assert.AreEqual(3, view.RenderCount);
        Assert.AreEqual(101u, view.LastSnapshot.SelectedWeaponEntityIdentifier);
        CollectionAssert.AreEqual(new uint[] { 101 }, view.LastSnapshot.Weapons);
    }

    private sealed class RecordingInventoryView : IPlayerInventoryView
    {
        public int RenderCount { get; private set; }
        public PlayerInventorySnapshot LastSnapshot { get; private set; }

        public void Render(PlayerInventorySnapshot snapshot)
        {
            RenderCount++;
            LastSnapshot = snapshot;
        }
    }
}

namespace SimsEngine.Simulation;

public sealed class ToddlerRemoval
{
    public const uint WorkerGuid = 0x99d14201;
    private const int PortalGuid = unchecked((int)0x81e6bef9);
    private const int AttemptGap = 90, Attempts = 6;

    public XPerson Child { get; }
    public XPerson Worker { get; }
    private readonly ObjectPosition street;
    private readonly string title;
    private bool leaving;
    private int wait, attempts;

    private ToddlerRemoval(XPerson child, XPerson worker, ObjectPosition street, string title) =>
        (Child, Worker, this.street, this.title) = (child, worker, street, title);

    public static bool Begin(SimulationWorld world, XPerson child, string title)
    {
        if (world.ToddlerRemoval != null) return world.ToddlerRemoval.Child == child;
        if (child.Youth != YouthStage.Toddler || child.PendingYouth != null || child[PersonData.IsPersonAtWorkSchool] != 0 ||
            world.ObjectFactory == null) return false;
        var streets = world.WalkOrder.Where(item => item.TypeRecord?.Key == PortalGuid && item.Position.X > 0)
            .OrderBy(item => Math.Abs(item.Position.X - child.Position.X) + Math.Abs(item.Position.Y - child.Position.Y))
            .Select(item => item.Position).ToArray();
        if (streets.Length == 0 || world.ObjectFactory(unchecked((int)WorkerGuid)) is not XPerson worker) return false;
        world.Add(worker);
        world.InitializeCreatedPerson(worker);
        world.InitializeCreatedObject(worker);
        world.InitializeCreatedPerson(worker);
        world.SetObjectPosition(worker, streets[0]);
        world.ToddlerRemoval = new(child, worker, streets[0], title);
        return true;
    }

    internal bool Suspends(XPerson sim) => sim == Worker;

    internal void Tick(SimulationWorld world)
    {
        var here = world.ObjectById(Worker.Id) == Worker;
        if (world.ObjectById(Child.Id) != Child || Child.Youth != YouthStage.Toddler)
        {
            world.ToddlerRemoval = null;
            if (here) world.KillObject(Worker.Id);
            return;
        }
        if (!here) { world.ToddlerRemoval = null; return; }
        if (leaving)
        {
            if (Worker.NativeRoute != null) return;
            Take(world);
            return;
        }
        if (Worker.ToddlerCarry is { } pair)
        {
            if (Child.Crib != null || !pair.Walking) return;
            if (Worker.NativeRoute != null) return;
            leaving = Worker.Position == street || world.StartDirectPositionRoute(Worker, street);
            if (!leaving) Take(world);
            return;
        }
        if (Worker.NativeRoute != null || wait-- > 0) return;
        wait = AttemptGap;
        Child.Play?.Interrupt(world);
        if (Child.ToddlerCarry != null || Child.Story != null || Child.Huggle != null || Child.Potty != null) return;
        if (Child.Crib is { } bed && world.ObjectById(bed.Id) is { } crib
                ? ToddlerCrib.Use(world, crib, Child, Worker, title, CribAction.PickUp)
                : new ToddlerCarry(Worker, Child).Begin(world, false)) return;
        if (++attempts < Attempts) return;
        if (attempts == Attempts && ToddlerCarry.Neighbors(world, Child, Worker).FirstOrDefault() is { Height: > 0 } near)
            world.SetObjectPosition(Worker, near);
        else Take(world);
    }

    private void Take(SimulationWorld world)
    {
        Worker.ToddlerCarry?.Detach();
        if (world.Neighbors.TryGetValue(Child[PersonData.NeighborId], out var neighbor)) GenericSimsCallPrimitive.RemoveFromFamily(world, neighbor);
        world.ToddlerRemoval = null;
        world.KillObject(Child.Id);
        world.KillObject(Worker.Id);
    }
}

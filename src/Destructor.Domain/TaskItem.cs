namespace Destructor.Domain;

public enum TaskIcon
{
    None, Document, Camera, Package, Coffee, Light, Auto, Mail, House, Tools, Book, Pine, Sail,
    Briefcase, Clipboard, Folder, Meeting, Chart, Presentation, Printer, Stamp, Pen, Calendar,
    Building, Phone, Chat, Video, Megaphone, Person, Contacts, Team, Handshake, Feedback,
    Send, Bell, Key, Sofa, Bed, Bath, Clean, Laundry, Shirt, Hanger,
    Trash, Plant, Lamp, Cart, Bag, Store, Card, Wallet, Money, Coins,
    Piggy, Bank, Receipt, Tag, Meal, Pot, Bread, Carrot, Orange, Fish,
    Pizza, Burger, Cake, Icecream, Wine, Gas, Tire, Garage, Battery, Steering,
    Truck, Bus, Train, Bike, Motorcycle, Scooter, Plane, Luggage, Ticket, Map,
    Location, Compass, Globe, Tent, Backpack, Umbrella, Boat, Heart, Doctor, Hospital,
    Medicine, Aid, Tooth, Eye, Glasses, Pulse, Brain, Syringe, Thermometer, Barbell,
    Run, Walk, Swim, Football, Basketball, Tennis, Volleyball, Boxing, Timer, Medal,
    Trophy, Student, Notebook, Pencil, Paint, Brush, Calculator, Science, Language, Puzzle,
    Target, Laptop, Desktop, Mobile, Keyboard, Mouse, Wifi, Cloud, Disk, Database,
    Code, Bug, Lock, Image, Movie, Music, Headphones, Mic, Guitar, Game,
    Tv, Balloon, Gift, Confetti, Mountain, Sun, Moon, Water, Snow, Leaf,
    Flower, Tree, Seedling, Shovel, Recycle, Baby, Stroller, Toy, Cap, Dog,
    Cat, Paw, Bone, Bird, Rabbit, Butterfly, Horse, Hammer, Screwdriver, Ruler,
    Scissors, Gear, Plug, Bolt, Dropper, Ladder, Bucket, Pipe
}

public sealed record TaskItem
{
    public Guid Id { get; }
    public TaskText Text { get; private init; }
    public TaskIcon Icon { get; private init; }
    public TaskList List { get; private init; }
    public int? Position { get; private init; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private init; }
    public DateTimeOffset? CompletedAt { get; private init; }

    private TaskItem(Guid id, TaskText text, TaskList list, int? position,
        DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? completedAt, TaskIcon icon)
    {
        if (id == Guid.Empty || !Enum.IsDefined(list) || position is <= 0 ||
            position.HasValue == completedAt.HasValue || updatedAt < createdAt ||
            completedAt < createdAt || completedAt > updatedAt)
            throw new ArgumentException("Некорректное состояние задачи.");

        Id = id;
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Icon = ValidateIcon(icon);
        List = list;
        Position = position;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        CompletedAt = completedAt;
    }

    public static TaskItem Create(Guid id, TaskText text, TaskPlacement placement, DateTimeOffset now,
        TaskIcon icon = TaskIcon.None) =>
        new(id, text, placement.List, placement.Position, now, now, null, icon);

    public static TaskItem Restore(Guid id, TaskText text, TaskList list, int? position,
        DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? completedAt, TaskIcon icon = TaskIcon.None) =>
        new(id, text, list, position, createdAt, updatedAt, completedAt, icon);

    public TaskItem Edit(TaskText text, DateTimeOffset now) => Edit(text, Icon, now);

    public TaskItem Edit(TaskText text, TaskIcon icon, DateTimeOffset now)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(text);
        return Text == text && Icon == icon ? this :
            this with { Text = text, Icon = ValidateIcon(icon), UpdatedAt = ChangedAt(now) };
    }

    private static TaskIcon ValidateIcon(TaskIcon icon) => Enum.IsDefined(icon) ? icon :
        throw new TaskRuleException("invalid_icon", "Выберите значок из палитры.");

    public TaskItem Move(TaskPlacement target, DateTimeOffset now)
    {
        EnsureActive();
        if (target.List == List && target.Position == Position)
            return this;

        return this with { List = target.List, Position = target.Position, UpdatedAt = ChangedAt(now) };
    }

    public TaskItem Complete(DateTimeOffset now)
    {
        EnsureActive();
        var at = ChangedAt(now);
        return this with { CompletedAt = at, Position = null, UpdatedAt = at };
    }

    public TaskItem Reopen(ListSizes sizes, int? position, DateTimeOffset now)
    {
        if (CompletedAt is null)
            throw new TaskRuleException("task_active", "Задача уже находится в активном списке.");

        var target = sizes.Place(List, position);
        return this with { CompletedAt = null, Position = target.Position, UpdatedAt = ChangedAt(now) };
    }

    private DateTimeOffset ChangedAt(DateTimeOffset now) => now < UpdatedAt ? UpdatedAt : now;

    private void EnsureActive()
    {
        if (CompletedAt.HasValue)
            throw new TaskRuleException("task_completed", "Задача уже выполнена. Сначала верните её в список.");
    }
}

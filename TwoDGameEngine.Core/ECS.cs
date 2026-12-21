using System.Numerics;

namespace TwoDGameEngine.Core;

public readonly record struct EntityHandle(int Id, int Generation);

internal interface IComponentPool
{
    bool Contains(int entityId);
    void Remove(int entityId);
}

internal sealed class ComponentPool<T> : IComponentPool
{
    private readonly Dictionary<int, T> components = new();
    public void Set(int entityId, T component) => components[entityId] = component;
    public T Get(int entityId) => components[entityId];
    public bool TryGet(int entityId, out T component) => components.TryGetValue(entityId, out component!);
    public bool Contains(int entityId) => components.ContainsKey(entityId);
    public void Remove(int entityId) => components.Remove(entityId);
    public IEnumerable<int> EntityIds => components.Keys;
}

public sealed class Registry
{
    private readonly Dictionary<Type, IComponentPool> pools = new();
    private readonly Dictionary<int, int> generations = new();
    private readonly HashSet<int> alive = new();
    private readonly HashSet<int> killed = new();
    private readonly Queue<int> freeIds = new();
    private readonly Dictionary<string, HashSet<EntityHandle>> tags = new();
    private readonly Dictionary<string, HashSet<EntityHandle>> groups = new();
    private int nextId;

    public IReadOnlyCollection<EntityHandle> Entities =>
        alive
            .Where(id => !killed.Contains(id))
            .Select(id => new EntityHandle(id, generations[id]))
            .ToArray();

    public EntityHandle CreateEntity()
    {
        var id = freeIds.Count > 0 ? freeIds.Dequeue() : nextId++;
        generations[id] = generations.TryGetValue(id, out var generation) ? generation : 0;
        alive.Add(id);
        return new EntityHandle(id, generations[id]);
    }

    public bool IsAlive(EntityHandle entity) =>
        alive.Contains(entity.Id) &&
        !killed.Contains(entity.Id) &&
        generations.TryGetValue(entity.Id, out var generation) &&
        generation == entity.Generation;

    public void KillEntity(EntityHandle entity)
    {
        if (IsAlive(entity))
            killed.Add(entity.Id);
    }

    public void Update()
    {
        foreach (var id in killed)
        {
            if (!alive.Remove(id))
                continue;

            foreach (var pool in pools.Values)
                pool.Remove(id);
            RemoveEntityMembership(id);
            generations[id]++;
            freeIds.Enqueue(id);
        }
        killed.Clear();
    }

    public void AddComponent<T>(EntityHandle entity, T component)
    {
        if (!IsAlive(entity))
            throw new InvalidOperationException($"Entity {entity.Id}:{entity.Generation} is not alive.");
        var pool = GetOrCreatePool<T>();
        pool.Set(entity.Id, component);
    }

    public T GetComponent<T>(EntityHandle entity)
    {
        if (!TryGetComponent(entity, out T component))
            throw new KeyNotFoundException($"Entity {entity.Id} does not have component {typeof(T).Name}.");
        return component;
    }

    public bool TryGetComponent<T>(EntityHandle entity, out T component)
    {
        if (pools.TryGetValue(typeof(T), out var pool))
            return ((ComponentPool<T>)pool).TryGet(entity.Id, out component!);
        component = default!;
        return false;
    }

    public bool HasComponent<T>(EntityHandle entity) =>
        pools.TryGetValue(typeof(T), out var pool) && pool.Contains(entity.Id);

    public void RemoveComponent<T>(EntityHandle entity)
    {
        if (pools.TryGetValue(typeof(T), out var pool))
            pool.Remove(entity.Id);
    }

    public IEnumerable<EntityHandle> Query<T>()
    {
        if (!pools.TryGetValue(typeof(T), out var pool))
            return Array.Empty<EntityHandle>();
        var typed = (ComponentPool<T>)pool;
        return typed.EntityIds.Select(id => new EntityHandle(id, generations[id])).Where(IsAlive).ToArray();
    }

    public IEnumerable<EntityHandle> Query<T1, T2>()
    {
        if (!pools.TryGetValue(typeof(T1), out var pool1) || !pools.TryGetValue(typeof(T2), out var pool2))
            return Array.Empty<EntityHandle>();
        var typed1 = (ComponentPool<T1>)pool1;
        var typed2 = (ComponentPool<T2>)pool2;
        return typed1.EntityIds
            .Where(typed2.Contains)
            .Select(id => new EntityHandle(id, generations[id]))
            .Where(IsAlive)
            .ToArray();
    }

    public IEnumerable<EntityHandle> Query<T1, T2, T3>()
    {
        if (!pools.TryGetValue(typeof(T1), out var pool1) ||
            !pools.TryGetValue(typeof(T2), out var pool2) ||
            !pools.TryGetValue(typeof(T3), out var pool3))
            return Array.Empty<EntityHandle>();
        var typed1 = (ComponentPool<T1>)pool1;
        var typed2 = (ComponentPool<T2>)pool2;
        var typed3 = (ComponentPool<T3>)pool3;
        return typed1.EntityIds
            .Where(typed2.Contains)
            .Where(typed3.Contains)
            .Select(id => new EntityHandle(id, generations[id]))
            .Where(IsAlive)
            .ToArray();
    }

    public void Tag(EntityHandle entity, string tag)
    {
        if (!tags.TryGetValue(tag, out var set))
            tags[tag] = set = new HashSet<EntityHandle>();
        set.Add(entity);
    }

    public void Group(EntityHandle entity, string group)
    {
        if (!groups.TryGetValue(group, out var set))
            groups[group] = set = new HashSet<EntityHandle>();
        set.Add(entity);
    }

    public bool HasTag(EntityHandle entity, string tag) => tags.TryGetValue(tag, out var set) && set.Contains(entity);
    public bool BelongsToGroup(EntityHandle entity, string group) => groups.TryGetValue(group, out var set) && set.Contains(entity);

    private ComponentPool<T> GetOrCreatePool<T>()
    {
        if (!pools.TryGetValue(typeof(T), out var pool))
            pools[typeof(T)] = pool = new ComponentPool<T>();
        return (ComponentPool<T>)pool;
    }

    private void RemoveEntityMembership(int id)
    {
        var stale = new EntityHandle(id, generations[id]);
        foreach (var set in tags.Values.Concat(groups.Values))
            set.RemoveWhere(entity => entity.Id == id);
    }
}

public sealed class EventBus
{
    private readonly Dictionary<Type, List<Delegate>> subscribers = new();
    private readonly Queue<(Type Type, object Event)> pending = new();

    public void Subscribe<T>(Action<T> handler)
    {
        if (!subscribers.TryGetValue(typeof(T), out var handlers))
            subscribers[typeof(T)] = handlers = new List<Delegate>();
        handlers.Add(handler);
    }

    public void Emit<T>(T gameEvent) where T : notnull
    {
        pending.Enqueue((typeof(T), gameEvent));
    }

    public void Process()
    {
        while (pending.Count > 0)
        {
            var (type, gameEvent) = pending.Dequeue();
            if (!subscribers.TryGetValue(type, out var handlers))
                continue;
            foreach (var handler in handlers.ToArray())
                ((dynamic)handler)((dynamic)gameEvent);
        }
    }

    public void Clear() => pending.Clear();
}

namespace SnapStack.Deduplicate.Detection;

/// <summary>Union-find over the indices 0..count-1.</summary>
public sealed class DisjointSets
{
    private readonly int[] _parent;

    public DisjointSets(int count) => _parent = Enumerable.Range(0, count).ToArray();

    public void Union(int a, int b)
    {
        var (rootA, rootB) = (Find(a), Find(b));

        // The smaller index always becomes the root, so results do not depend on the order of unions.
        if (rootA < rootB) _parent[rootB] = rootA;
        else _parent[rootA] = rootB;
    }

    /// <summary>The sets with at least <paramref name="minSize"/> members, each in ascending index order.</summary>
    public List<List<int>> Groups(int minSize)
    {
        var byRoot = new Dictionary<int, List<int>>();
        for (var i = 0; i < _parent.Length; i++)
        {
            var root = Find(i);
            if (!byRoot.TryGetValue(root, out var members))
                byRoot[root] = members = [];
            members.Add(i);
        }

        return byRoot.Values.Where(members => members.Count >= minSize).ToList();
    }

    private int Find(int i)
    {
        while (_parent[i] != i)
        {
            _parent[i] = _parent[_parent[i]];
            i = _parent[i];
        }

        return i;
    }
}

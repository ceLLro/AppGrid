using System;
using System.IO;
using System.Linq;

// Use stable IDs across a drag. A scan may finish between mouse down and mouse up.
sealed partial class GridMove
{
    public readonly string File, Group, Destination, TargetFile;
    readonly int restoreIndex;
    readonly bool originalManual;
    readonly bool? hide;
    readonly string[] categoryOrder;

    GridMove(string file, string group, string destination, string target, int index, bool manual)
    {
        File = file;
        Group = group;
        Destination = destination;
        TargetFile = target;
        restoreIndex = index;
        originalManual = manual;
    }

    public static GridMove Category(string group, string destination)
    {
        return new GridMove(null, group, destination, null, -1, false);
    }

    public static GridMove App(Item app, string destination, string target = null)
    {
        return new GridMove(app.File, app.Group, destination, target, -1, false);
    }

    GridMove(Item app, bool hidden, bool manual)
    {
        File = app.File;
        Group = Destination = app.Group;
        hide = hidden;
        originalManual = manual;
    }

    public static GridMove Hide(Item app)
    {
        return new GridMove(app, true, true);
    }

    GridMove(Item app, string[] order)
    {
        File = app.File;
        Group = Destination = app.Group;
        categoryOrder = order;
    }

    public static GridMove SortCategory(Item app)
    {
        return new GridMove(app, new string[0]);
    }

    GridMove ArrangeCategory(Catalog model, Item app)
    {
        var slots = Enumerable.Range(0, model.Apps.Count)
            .Where(i => model.Apps[i].Group == Group && model.Apps[i].State == "Grid").ToList();
        var before = slots.Select(i => model.Apps[i].File).ToArray();
        if (categoryOrder.Length == 0)
        {
            model.SortGroup(Group);
            if (before.SequenceEqual(slots.Select(i => model.Apps[i].File))) return null;
        }
        else
        {
            // Undo touches only the apps that participated in the sort. New
            // apps discovered in the meantime stay where the scan put them.
            var items = slots.Select(i => model.Apps[i]).ToDictionary(a => a.File, StringComparer.OrdinalIgnoreCase);
            if (categoryOrder.Any(file => !items.ContainsKey(file))) return null;
            var original = new System.Collections.Generic.HashSet<string>(categoryOrder, StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (int i in slots)
                if (original.Contains(model.Apps[i].File))
                    model.Apps[i] = items[categoryOrder[n++]];
        }
        return new GridMove(app, before);
    }

    public string RevealGroup { get { return File == null ? Group : Destination; } }

    // Return the inverse operation. A rejected or redundant drop makes no change.
    public GridMove Apply(Catalog model)
    {
        if (ChangesFavorites) return ApplyFavorites(model);
        int destination = model.Groups.FindIndex(g => g.Id == Destination);
        if (destination < 0) return null;
        if (File == null)
        {
            int from = model.Groups.FindIndex(g => g.Id == Group);
            int to = restoreIndex < 0 ? destination : restoreIndex;
            if (from < 0 || from == to || to >= model.Groups.Count) return null;
            var moved = model.Groups[from];
            model.Groups.RemoveAt(from);
            model.Groups.Insert(to, moved);
            return new GridMove(null, Group, Group, null, from, false);
        }

        int old = model.Apps.FindIndex(a => a.File.Equals(File, StringComparison.OrdinalIgnoreCase));
        if (old < 0) return null;
        var app = model.Apps[old];
        if (hide.HasValue)
        {
            if (app.Group != Group || app.State != (hide.Value ? "Grid" : "Hidden")) return null;
            var restore = new GridMove(app, !hide.Value, app.Manual);
            app.State = hide.Value ? "Hidden" : "Grid";
            app.Manual = originalManual;
            return restore;
        }
        if (app.Group != Group || app.State != "Grid") return null;
        if (categoryOrder != null) return ArrangeCategory(model, app);
        int index = restoreIndex;
        if (index < 0)
        {
            if (TargetFile != null)
            {
                index = model.Apps.FindIndex(a => a.Group == Destination && a.State == "Grid" &&
                    a.File.Equals(TargetFile, StringComparison.OrdinalIgnoreCase));
                if (index < 0 || index == old) return null;
            }
            else
            {
                if (Group == Destination) return null;
                // A drop on the category itself appends to that category.
                int last = model.Apps.FindLastIndex(a => a.Group == Destination && a.State == "Grid");
                index = last < 0 ? model.Apps.Count - 1 : last + (old < last ? 0 : 1);
            }
        }
        if (index >= model.Apps.Count) return null;
        var inverse = new GridMove(File, Destination, Group, null, old, app.Manual);
        model.Apps.RemoveAt(old);
        app.Group = Destination;
        app.Manual = restoreIndex < 0 || originalManual;
        model.Apps.Insert(index, app);
        return inverse;
    }

    public sealed class Result
    {
        public Catalog Model;
        public GridMove Undo;
    }

    public Result Commit(Catalog current)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var next = attempt == 0 ? current.Copy() : Catalog.Read();
            var undo = Apply(next);
            if (undo == null) return null;
            // Do not overwrite another revision, including a concurrent discovery pass.
            if (next.Save(true)) return new Result { Model = next, Undo = undo };
        }
        throw new IOException("The app library is being updated. Please try the change again.");
    }
}

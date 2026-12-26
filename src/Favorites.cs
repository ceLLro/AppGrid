using System;
using System.Collections.Generic;
using System.Linq;

public partial class Catalog
{
    public bool FavoritesAZ;

    // Earlier layouts displayed pins in category order. Capture that order on
    // migration, then make it independent of app and category positions.
    public void NormalizeFavoriteOrder()
    {
        if (!Apps.Any(a => a.Favorite && a.FavoriteOrder < 0)) return;
        var ordered = Groups.SelectMany(g => Apps.Where(a => a.Favorite && a.Group == g.Id))
            .OrderBy(a => a.FavoriteOrder < 0 ? int.MaxValue : a.FavoriteOrder).ToList();
        for (int i = 0; i < ordered.Count; i++) ordered[i].FavoriteOrder = i;
    }

    public List<Item> Favorites(bool manual = false)
    {
        NormalizeFavoriteOrder();
        var ordered = Apps.Where(a => a.Favorite).OrderBy(a => a.FavoriteOrder);
        if (!manual && FavoritesAZ)
            return ordered.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return ordered.ToList();
    }

    internal void SetFavoriteOrder(List<Item> items)
    {
        foreach (var a in Apps.Where(a => a.Favorite))
        {
            a.Favorite = false;
            a.FavoriteOrder = -1;
        }
        for (int i = 0; i < items.Count; i++)
        {
            items[i].Favorite = true;
            items[i].FavoriteOrder = i;
        }
    }
}

sealed partial class GridMove
{
    enum StarAction { None, Pin, Remove, Reorder, Sort, Restore }

    readonly StarAction starAction;
    readonly bool after, previousAZ;
    readonly string[] previousPins;
    public bool ChangesFavorites { get { return starAction != StarAction.None; } }
    public bool RemovesFavorite { get { return starAction == StarAction.Remove; } }

    GridMove(StarAction action, string file, string target, bool insertAfter)
    {
        starAction = action;
        File = file;
        TargetFile = target;
        after = insertAfter;
    }

    GridMove(Catalog before)
    {
        starAction = StarAction.Restore;
        previousAZ = before.FavoritesAZ;
        previousPins = before.Favorites(true).Select(a => a.File).ToArray();
    }

    public static GridMove Pin(Item app, Item target = null, bool insertAfter = false)
    {
        return new GridMove(app.Favorite ? StarAction.Reorder : StarAction.Pin,
            app.File, target == null ? null : target.File, insertAfter);
    }

    public static GridMove Unpin(Item app)
    {
        return new GridMove(StarAction.Remove, app.File, null, false);
    }

    public static GridMove ToggleAZ()
    {
        return new GridMove(StarAction.Sort, null, null, false);
    }

    GridMove ApplyFavorites(Catalog model)
    {
        var inverse = new GridMove(model);
        if (starAction == StarAction.Sort)
        {
            model.FavoritesAZ = !model.FavoritesAZ;
            return inverse;
        }
        if (starAction == StarAction.Restore)
        {
            var byFile = model.Apps.ToDictionary(a => a.File, StringComparer.OrdinalIgnoreCase);
            if (previousPins.Any(file => !byFile.ContainsKey(file))) return null;
            model.SetFavoriteOrder(previousPins.Select(file => byFile[file]).ToList());
            model.FavoritesAZ = previousAZ;
            return inverse;
        }
        var app = model.Apps.FirstOrDefault(a => a.File.Equals(File, StringComparison.OrdinalIgnoreCase));
        if (app == null || app.State != "Grid") return null;
        bool wasPinned = starAction != StarAction.Pin;
        if (wasPinned != app.Favorite) return null;

        bool reorder = starAction == StarAction.Reorder;
        // New pins keep alphabetical sorting enabled. A deliberate reorder starts
        // with what is visible, while toggling A–Z off restores the old order.
        var list = model.Favorites(!reorder);
        var original = list.ToArray();
        list.Remove(app);
        if (starAction != StarAction.Remove)
        {
            int index = list.Count;
            if (TargetFile != null && (reorder || !model.FavoritesAZ))
            {
                index = list.FindIndex(a => a.File.Equals(TargetFile, StringComparison.OrdinalIgnoreCase));
                if (index < 0) return null;
                if (after) index++;
            }
            list.Insert(index, app);
        }
        if (list.SequenceEqual(original)) return null;
        if (reorder) model.FavoritesAZ = false;
        model.SetFavoriteOrder(list);
        return inverse;
    }
}

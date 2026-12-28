using System.Collections.ObjectModel;

namespace TrayHub.App.ViewModels;

public static class ListSync
{
    /// <summary>
    /// Updates rows in place instead of rebuilding the list, so keyboard focus, Narrator's position and
    /// anything half typed survive a live change.
    /// </summary>
    public static void Apply<TRow, TItem>(ObservableCollection<TRow> rows, IReadOnlyList<TItem> items,
        Func<TRow, TItem, bool> same, Func<TItem, TRow> create, Action<TRow, TItem> update)
    {
        for (int i = 0; i < items.Count; i++)
        {
            TItem item = items[i];
            int found = -1;
            for (int j = i; j < rows.Count && found < 0; j++)
            {
                found = same(rows[j], item) ? j : -1;
            }

            if (found < 0)
            {
                rows.Insert(i, create(item));
            }
            else if (found != i)
            {
                rows.Move(found, i);
            }

            update(rows[i], item);
        }

        while (rows.Count > items.Count)
        {
            rows.RemoveAt(rows.Count - 1);
        }
    }
}

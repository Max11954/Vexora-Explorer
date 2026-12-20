using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace VexoraExplorer.Models;

/// <summary>ObservableCollection mit Batch-Hinzufügen. Ein Batch löst nur ein Reset-Ereignis aus.</summary>
public sealed class RangeObservableCollection<T> : ObservableCollection<T>
{
    private bool _suppressNotifications;

    public void AddRange(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _suppressNotifications = true;
        try
        {
            foreach (var item in items) Add(item);
        }
        finally
        {
            _suppressNotifications = false;
        }
        RaiseReset();
    }

    public void ReplaceAll(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _suppressNotifications = true;
        try
        {
            Items.Clear();
            foreach (var item in items) Items.Add(item);
        }
        finally
        {
            _suppressNotifications = false;
        }
        RaiseReset();
    }

    public void ClearSilent()
    {
        _suppressNotifications = true;
        try
        {
            Items.Clear();
        }
        finally
        {
            _suppressNotifications = false;
        }
        RaiseReset();
    }

    protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
    {
        if (!_suppressNotifications) base.OnCollectionChanged(e);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (!_suppressNotifications) base.OnPropertyChanged(e);
    }

    private void RaiseReset()
    {
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}

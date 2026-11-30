using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using DigitalLogistics.Filtering;
using DigitalLogistics.Storage.Indexables;
using DigitalLogistics.Storage.Indexing;
using DigitalLogistics.Storage.Items;
using DigitalLogistics.Tracing;

namespace DigitalLogistics.Storage
{
    public abstract class ItemStorageProvider : StorageProvider
    {
        private StorageIndex storageIndex = new();
        private StorageIndex rebuildingIndex;
        private HashSet<int> changedDuringRebuild;
        private Func<IEnumerable<CachedItem>> readItems;
        private Func<int, bool> contains;
        private Action unbind;
        public int Size => Available ? storageIndex.Size : 0;
        internal event Action<int> ItemChanged;

        protected ItemStorageProvider(Func<bool> canAccess = null) : base(canAccess) { }

        internal void BindIndex<T>(Indexable<T> source, Func<T, int> getId, Func<T, CachedItem> project)
        {
            readItems = () => ReadItems(source, getId, project);
            contains = source.Contains;
            source.UnitAdded += Update;
            source.UnitChanged += Update;
            source.UnitRemoved += Remove;
            unbind = () =>
            {
                source.UnitAdded -= Update;
                source.UnitChanged -= Update;
                source.UnitRemoved -= Remove;
            };
            Refresh();

            void Update(T unit) => UpdateIndex(getId(unit), project(unit));
            void Remove(T unit) => UpdateIndex(getId(unit), null);
        }

        private IEnumerable<CachedItem> ReadItems<T>(Indexable<T> source, Func<T, int> getId, Func<T, CachedItem> project)
        {
            foreach (var unit in source.Enumerate())
            {
                if (changedDuringRebuild.Contains(getId(unit))) continue;
                if (project(unit) is { } item) yield return item;
            }
        }

        private void UpdateIndex(int id, CachedItem item)
        {
            bool changed = storageIndex.Remove(id);
            if (item != null) changed |= storageIndex.Add(item);
            if (rebuildingIndex != null)
            {
                changedDuringRebuild.Add(id);
                rebuildingIndex.Remove(id);
                if (item != null) rebuildingIndex.Add(item);
            }
            if (!changed) return;
            ItemChanged?.Invoke(id);
            NotifyChanged();
        }

        protected sealed override void DisposeCore() => unbind?.Invoke();
        public bool Contains(int uniqueId) => Available && storageIndex.Contains(uniqueId) && contains(uniqueId);
        internal CachedItem FindIndexedItem(int uniqueId) => Available ? storageIndex.Find(uniqueId) : null;

        public void Refresh()
        {
            var work = RefreshCoroutine(null);
            try { while (work.MoveNext()) { } }
            finally { (work as IDisposable)?.Dispose(); }
        }

        public IEnumerator RefreshCoroutine(Action onItemProcessed)
        {
            if (Disposed || rebuildingIndex != null) yield break;
            rebuildingIndex = new StorageIndex();
            changedDuringRebuild = new HashSet<int>();
            try
            {
                foreach (var item in readItems())
                {
                    if (Disposed) yield break;
                    rebuildingIndex.Add(item);
                    onItemProcessed?.Invoke();
                    yield return null;
                }
                if (!Disposed)
                {
                    storageIndex = rebuildingIndex;
                    NotifyChanged();
                }
            }
            finally
            {
                rebuildingIndex = null;
                changedDuringRebuild = null;
            }
        }

        public IAsyncEnumerable<CachedItem> SearchAsync(
            CachedItemExpression expression,
            StorageSort.SortBy sortBy = StorageSort.SortBy.IDENTIFIER,
            bool reverse = false,
            CancellationToken cancellationToken = default) =>
            SearchAsync(null, expression, sortBy, reverse, cancellationToken);

        internal async IAsyncEnumerable<CachedItem> SearchAsync(
            SearchMeasurement trace,
            CachedItemExpression expression,
            StorageSort.SortBy sortBy = StorageSort.SortBy.IDENTIFIER,
            bool reverse = false,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var lookup = new TraceTimer(trace != null);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var filteredExpression = expression.And(Filter);
                if (!Available || !storageIndex.MayMatch(filteredExpression)) yield break;
                var budget = Stopwatch.StartNew();
                using var enumerator = storageIndex.GetEnumerator(sortBy, reverse);
                while (enumerator.MoveNext())
                {
                    if (!Available) yield break;
                    cancellationToken.ThrowIfCancellationRequested();
                    var item = enumerator.Current;
                    if (filteredExpression.Evaluate(item))
                    {
                        lookup.Pause();
                        yield return item;
                        budget.Restart();
                        lookup.Resume();
                    }
                    if (budget.Elapsed.TotalMilliseconds >= DigitalLogistics.Instance.Settings.SearchBudgetMilliseconds.Value)
                    {
                        lookup.Pause();
                        await Task.Yield();
                        budget.Restart();
                        lookup.Resume();
                    }
                }
            }
            finally { trace?.AddLookup(lookup.ElapsedTicks); }
        }
    }
}

using System;
using System.Collections.Generic;

namespace DigitalLogistics.Storage.Indexables
{
    internal interface Indexable<T>
    {
        event Action<T> UnitAdded;
        event Action<T> UnitChanged;
        event Action<T> UnitRemoved;
        IEnumerable<T> Enumerate();
        bool Contains(int id);
    }
}

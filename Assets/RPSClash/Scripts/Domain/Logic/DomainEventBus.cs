using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    public delegate void DomainEventHandler<TEvent>(in TEvent domainEvent) where TEvent : struct, IDomainEvent;

    /// <summary>
    /// Modern Pure C# strongly-typed Pub/Sub event bus (zero MonoBehaviour, zero reflection).
    /// Supports `in` struct passing to avoid struct copies and returns `IDisposable` tokens for clean unsubscription.
    /// </summary>
    public sealed class DomainEventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new();

        public IDisposable Subscribe<TEvent>(DomainEventHandler<TEvent> handler)
            where TEvent : struct, IDomainEvent
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            Type key = typeof(TEvent);
            if (!_handlers.TryGetValue(key, out List<Delegate> list))
            {
                list = new List<Delegate>(4);
                _handlers[key] = list;
            }

            if (!list.Contains(handler))
            {
                list.Add(handler);
            }

            return new SubscriptionToken(() => Unsubscribe(handler));
        }

        public void Unsubscribe<TEvent>(DomainEventHandler<TEvent> handler)
            where TEvent : struct, IDomainEvent
        {
            if (handler == null) return;

            if (_handlers.TryGetValue(typeof(TEvent), out List<Delegate> list))
            {
                list.Remove(handler);
            }
        }

        public void Publish<TEvent>(in TEvent domainEvent)
            where TEvent : struct, IDomainEvent
        {
            if (!_handlers.TryGetValue(typeof(TEvent), out List<Delegate> list) || list.Count == 0)
            {
                return;
            }

            // Snapshot count to remain safe if a listener unsubscribes during dispatch.
            Delegate[] snapshot = list.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (snapshot[i] is DomainEventHandler<TEvent> typed)
                {
                    typed(in domainEvent);
                }
            }
        }

        public void Clear()
        {
            _handlers.Clear();
        }

        private sealed class SubscriptionToken : IDisposable
        {
            private Action _unsubscribe;

            public SubscriptionToken(Action unsubscribe)
            {
                _unsubscribe = unsubscribe;
            }

            public void Dispose()
            {
                _unsubscribe?.Invoke();
                _unsubscribe = null;
            }
        }
    }
}

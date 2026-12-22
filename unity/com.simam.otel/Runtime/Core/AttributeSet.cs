using System;
using System.Collections;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>Attributes in the order they were added. Keys are unique, because OTLP requires it.</summary>
    public sealed class AttributeSet : IReadOnlyCollection<KeyValuePair<string, AttributeValue>>
    {
        private readonly List<KeyValuePair<string, AttributeValue>> items = new List<KeyValuePair<string, AttributeValue>>();

        public int Count => items.Count;

        /// <summary>Adds the attribute, or replaces its value if the key is already there.</summary>
        public void Set(string key, AttributeValue value)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("An attribute needs a key.", nameof(key));
            }

            var item = new KeyValuePair<string, AttributeValue>(key, value);
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].Key == key)
                {
                    items[i] = item;
                    return;
                }
            }

            items.Add(item);
        }

        public List<KeyValuePair<string, AttributeValue>>.Enumerator GetEnumerator() => items.GetEnumerator();

        IEnumerator<KeyValuePair<string, AttributeValue>> IEnumerable<KeyValuePair<string, AttributeValue>>.GetEnumerator() =>
            items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
    }
}

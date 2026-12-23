using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;

namespace RoadsterRace.Runtime.UI.Spike
{
    /// <summary>
    /// U3.1.5: the page for VoiceOver. Neither framework tells the screen reader anything, so this builds Unity's separate
    /// accessibility hierarchy from the items both frameworks draw.
    /// </summary>
    public sealed class SpikeReader : IDisposable
    {
        private readonly Dictionary<AccessibilityNode,SpikeItem> _items = new Dictionary<AccessibilityNode,SpikeItem>();
        private bool _on;
        private AccessibilityNode _focus;
        // Frames until the positions are read again: a new or moved page has its layout only after this frame.
        private int _settling;

        public AccessibilityHierarchy Hierarchy { get; private set; }
        public static bool On => AssistiveSupport.isScreenReaderEnabled;

        public SpikeReader()
        {
            AssistiveSupport.nodeFocusChanged += Focused;
        }

        public void Dispose()
        {
            AssistiveSupport.nodeFocusChanged -= Focused;
            AssistiveSupport.activeHierarchy = null;
        }

        public void Show(SpikePage page)
        {
            _items.Clear();
            Hierarchy = new AccessibilityHierarchy();
            foreach (var item in page.Items)
            {
                var node = Hierarchy.AddNode(item.Label);
                _items.Add(node,item);
                node.role = item.Kind == SpikeKind.Header ? AccessibilityRole.Header : item.Kind == SpikeKind.Field ? AccessibilityRole.TextField
                    : item.IsButton ? AccessibilityRole.Button : AccessibilityRole.StaticText;
                // Pixels from the top left, as in Unity's own sample (a11y-public-sample).
                node.frameGetter = () =>
                {
                    var r = item.Frame();
                    return new Rect(r.x,Screen.height-r.yMax,r.width,r.height);
                };
                // A thumb on a pad reaches the game directly; iOS then sends no activation for it.
                if (item.Kind == SpikeKind.Pad) node.allowsDirectInteraction = true;
                if (item.IsButton || item.Kind == SpikeKind.Field) node.invoked += () => Invoke(item);
            }
            Refresh();
            Activate();
        }

        /// <summary>What a screen reader's activation of the item does.</summary>
        public static bool Invoke(SpikeItem item)
        {
            if (!item.IsEnabled || item.Press == null) return false;
            item.Press();
            return true;
        }

        /// <summary>Brings values and states up to date.</summary>
        public void Refresh()
        {
            foreach (var (node,item) in _items)
            {
                // A label that changes is the label; a field and a race value have a label and a value.
                bool labelled = item.Kind == SpikeKind.Field || item.Kind == SpikeKind.Pad || item.Spoken != null;
                string value = item.Value?.Invoke();
                if (value != null && labelled) node.value = value;
                else if (value != null) node.label = value;
                node.state = (item.IsSelected ? AccessibilityState.Selected : 0) | (item.IsEnabled ? 0 : AccessibilityState.Disabled);
            }
        }

        /// <summary>The list moved, so the positions did too.</summary>
        public void Moved()
        {
            if (_settling == 0) _settling = 2;
        }

        public void Update()
        {
            // Unity forgets the hierarchy while the screen reader is off. Its event for the switch is not raised for an override.
            if (On != _on && !_on) Activate();
            _on = On;
            if (_settling == 0 || --_settling > 0 || !_on) return;
            Hierarchy.RefreshNodeFrames();
            AssistiveSupport.notificationDispatcher.SendLayoutChanged();
        }

        private void Activate()
        {
            if (!On || Hierarchy == null) return;
            AssistiveSupport.activeHierarchy = Hierarchy;
            AssistiveSupport.notificationDispatcher.SendScreenChanged();
            _settling = 2;
        }

        private void Focused(AccessibilityNode node)
        {
            // The message about the new positions can bring the focus to the same item again; answering that would never end.
            if (node == _focus) return;
            _focus = node;
            if (node == null || !_items.TryGetValue(node,out var item) || item.Reveal == null) return;
            item.Reveal();
            Moved();
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    public enum UiKind { Header, Text, Button, Switch, Field, Pad }

    /// <summary>One thing on a page as a screen reader meets it: what it says, where it is and what it does.</summary>
    public sealed class UiItem
    {
        public UiKind Kind;
        public string Label = "";
        /// <summary>The part that changes: a field's text, a time, a pad's state.</summary>
        public Func<string> Value;
        public Func<bool> Selected, Enabled;
        public Action Press;
        public VisualElement Element;
        /// <summary>The list that holds it, or null.</summary>
        public ScrollView List;
        internal Func<Rect> Bounds;

        public bool IsSelected => Selected != null && Selected();
        public bool IsEnabled => Enabled == null || Enabled();
        public bool IsControl => Kind >= UiKind.Button;
        /// <summary>Where it is now, in screen pixels from the bottom left.</summary>
        public Rect Frame => Bounds();
    }

    /// <summary>
    /// The page for VoiceOver (ADR-0013). UI Toolkit tells the screen reader nothing at runtime, so this builds Unity's separate
    /// accessibility hierarchy from the items of the page.
    /// </summary>
    public sealed class ScreenReader : IDisposable
    {
        private readonly Dictionary<AccessibilityNode,UiItem> _items = new Dictionary<AccessibilityNode,UiItem>();
        private bool _on;
        private AccessibilityNode _focus;
        // Frames until the positions are read again: a new or moved page has its layout only after this frame.
        private int _settling;

        public AccessibilityHierarchy Hierarchy { get; private set; }
        public static bool On => AssistiveSupport.isScreenReaderEnabled;

        public ScreenReader()
        {
            AssistiveSupport.nodeFocusChanged += Focused;
        }

        public void Dispose()
        {
            AssistiveSupport.nodeFocusChanged -= Focused;
            AssistiveSupport.activeHierarchy = null;
        }

        /// <summary>No page: the test scene has nothing to read.</summary>
        public void Clear()
        {
            _items.Clear();
            Hierarchy = null;
            AssistiveSupport.activeHierarchy = null;
        }

        public void Show(IReadOnlyList<UiItem> items)
        {
            _items.Clear();
            Hierarchy = new AccessibilityHierarchy();
            foreach (var item in items)
            {
                var node = Hierarchy.AddNode(item.Label);
                _items.Add(node,item);
                node.role = item.Kind switch
                {
                    UiKind.Header => AccessibilityRole.Header, UiKind.Text => AccessibilityRole.StaticText, UiKind.Switch => AccessibilityRole.Toggle,
                    UiKind.Field => AccessibilityRole.TextField, _ => AccessibilityRole.Button,
                };
                // Pixels from the top left, as in Unity's own sample (a11y-public-sample).
                node.frameGetter = () =>
                {
                    var r = item.Frame;
                    return new Rect(r.x,Screen.height-r.yMax,r.width,r.height);
                };
                // A thumb on a pad reaches the game directly; iOS then sends no activation for it.
                if (item.Kind == UiKind.Pad) node.allowsDirectInteraction = true;
                if (item.IsControl) node.invoked += () => Invoke(item);
            }
            Refresh();
            Activate();
        }

        /// <summary>What a screen reader's activation of the item does.</summary>
        public static bool Invoke(UiItem item)
        {
            if (!item.IsEnabled || item.Press == null) return false;
            item.Press();
            return true;
        }

        /// <summary>Says a short message that the page also shows.</summary>
        public static void Say(string text)
        {
            if (On) AssistiveSupport.notificationDispatcher.SendAnnouncement(text);
        }

        /// <summary>Brings values and states up to date.</summary>
        public void Refresh()
        {
            foreach (var (node,item) in _items)
            {
                if (item.Value != null) node.value = item.Value();
                node.state = (item.IsSelected ? AccessibilityState.Selected : 0) | (item.IsEnabled ? 0 : AccessibilityState.Disabled);
            }
        }

        /// <summary>A list moved, so the positions did too.</summary>
        public void Moved()
        {
            if (_settling == 0) _settling = 2;
        }

        public void Update()
        {
            // Unity forgets the hierarchy while the screen reader is off. Its event for the switch is not raised for an override.
            if (On != _on && !_on) Activate();
            _on = On;
            if (Hierarchy == null || _settling == 0 || --_settling > 0 || !_on) return;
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
            if (node == null || !_items.TryGetValue(node,out var item) || item.List == null) return;
            item.List.ScrollTo(item.Element);
            Moved();
        }
    }
}

using System;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Small helpers for UI Toolkit. Structure lives in UXML (UI/), styling in USS (UI/Theme/); code only builds
    /// elements whose count varies (option buttons, list rows).
    /// </summary>
    public static class UiKit
    {
        /// <summary>
        /// Finds the element with the given name; if it is missing, throws an error naming the missing element
        /// (Q silently returns null and the error shows up much later somewhere else).
        /// </summary>
        public static T Need<T>(this VisualElement root, string name) where T : VisualElement
        {
            return root.Q<T>(name) ?? throw new InvalidOperationException(
                $"No {typeof(T).Name} named '{name}' found in the UI. Check the name= value in the UXML.");
        }

        public static VisualElement Need(this VisualElement root, string name) => root.Need<VisualElement>(name);

        public static Label Label(VisualElement parent, string text, string className = null)
        {
            var label = new Label(text);
            if (className != null) label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        public static Button Button(VisualElement parent, string text, Action onClick, string className = null)
        {
            var button = new Button(onClick) { text = text };
            if (className != null) button.AddToClassList(className);
            parent.Add(button);
            return button;
        }

        public static void Show(this VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public static bool IsShown(this VisualElement element) =>
            element.resolvedStyle.display != DisplayStyle.None && element.style.display != DisplayStyle.None;

        /// <summary>
        /// Clones the template (a UXML with a single root element) to the end of the parent and returns the clone's root.
        /// CloneTree instead of Instantiate: so no zero-size TemplateContainer gets in between.
        /// </summary>
        public static VisualElement Clone(VisualTreeAsset template, VisualElement parent)
        {
            if (!template) throw new InvalidOperationException("UI template is not assigned (ProjectSetup: Rebuild Everything).");
            int before = parent.childCount;
            template.CloneTree(parent);
            if (parent.childCount != before + 1)
                throw new InvalidOperationException($"Template {template.name} must have exactly one root element.");
            return parent[parent.childCount - 1];
        }

        /// <summary>
        /// For the automated test: acts as if the button was pressed. Goes through the real event path (a "submit"
        /// event); because the event is queued, the result shows up next frame.
        /// </summary>
        public static void PressForTest(Button button)
        {
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = button;
                button.SendEvent(e);
            }
        }
    }
}

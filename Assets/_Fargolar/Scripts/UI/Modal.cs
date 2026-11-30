using System;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Decision window: title, text and options (going hunting, offers, events). The only modal window type in
    /// the game: the backdrop darkens what is behind it, the map is not clickable and time stops. An option closes
    /// the window and then runs its action. Clicking outside does not close it; Esc closes it only if
    /// <see cref="Cancelable"/> (no option runs). Looks like a parchment (UI/Templates/Modal.uxml, UI/Theme/Modal.uss);
    /// each decision is a new clone of the template and is removed from the UI when closed.
    /// </summary>
    public class Modal : UiWindow
    {
        readonly Label title;
        readonly Label body;
        readonly VisualElement options;

        /// <summary>false: the player must pick an option.</summary>
        public bool Cancelable { get; set; } = true;

        public override bool IsModal => true;
        public override bool CloseOnBack => Cancelable;
        public override bool CloseOnOutsideClick => false;
        public override bool DestroyOnClose => true;

        Modal(VisualElement root) : base(root)
        {
            title = root.Need<Label>("title");
            body = root.Need<Label>("text");
            options = root.Need("options");
        }

        /// <summary>
        /// Example: <c>Modal.Show("Ava çık", "...", ("Ava çık", party.StartHunt), ("Vazgeç", null));</c>
        /// With no options a single "Tamam" (OK) button appears. Two options sit side by side; more are stacked vertically.
        /// </summary>
        public static Modal Show(string title, string body, params (string label, Action onChoose)[] options)
        {
            var manager = WindowManager.Instance;
            var modal = manager.Add(new Modal(UiKit.Clone(manager.ModalTemplate, manager.Layer)));
            modal.title.text = title;
            modal.body.text = body;
            modal.body.Show(!string.IsNullOrEmpty(body));

            if (options == null || options.Length == 0) options = new[] { ("Tamam", (Action)null) };
            modal.options.EnableInClassList("modal__options--vertical", options.Length > 2);
            foreach (var (label, onChoose) in options)
            {
                UiKit.Button(modal.options, label, () =>
                {
                    modal.Close();
                    onChoose?.Invoke();
                }, "modal__option");
            }

            modal.Open();
            return modal;
        }

        /// <summary>For the automated test: acts as if the button of option <paramref name="index"/> was pressed (the result shows up next frame).</summary>
        public void ChooseForTest(int index)
        {
            if (options.childCount > index && options[index] is Button button) UiKit.PressForTest(button);
        }
    }
}

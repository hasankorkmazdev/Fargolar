using System;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// UI Toolkit için küçük yardımcılar. Yapı UXML'de (UI/), görünüm USS'te (UI/Tema/) durur; koddan yalnız
    /// sayısı değişen öğeler (seçenek butonları, liste satırları) kurulur.
    /// </summary>
    public static class UiKit
    {
        /// <summary>
        /// Adı verilen öğeyi bulur; yoksa hangi öğenin eksik olduğunu söyleyerek hata verir
        /// (Q sessizce null döner, hata çok sonra başka yerde çıkar).
        /// </summary>
        public static T Need<T>(this VisualElement root, string name) where T : VisualElement
        {
            return root.Q<T>(name) ?? throw new InvalidOperationException(
                $"Arayüzde '{name}' adlı {typeof(T).Name} bulunamadı. UXML'deki name= değerini kontrol et.");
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
        /// Şablonu (tek kök öğeli UXML) hedefin sonuna kopyalar ve kopyanın kökünü döner. Instantiate yerine
        /// CloneTree: araya boyutsuz bir TemplateContainer girmesin.
        /// </summary>
        public static VisualElement Clone(VisualTreeAsset template, VisualElement parent)
        {
            if (!template) throw new InvalidOperationException("Arayüz şablonu bağlı değil (Kurulum: Her Şeyi Baştan Kur).");
            int before = parent.childCount;
            template.CloneTree(parent);
            if (parent.childCount != before + 1)
                throw new InvalidOperationException($"{template.name} şablonunun tek kök öğesi olmalı.");
            return parent[parent.childCount - 1];
        }

        /// <summary>
        /// Otomatik test için: butona basılmış gibi. Gerçek olay yolundan geçer ("submit" olayı); olay sıraya
        /// girdiği için sonuç bir sonraki karede görünür.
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

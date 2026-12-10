using Solutio.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using AudioSettings = Solutio.Settings.AudioSettings;

namespace Solutio.UI.Menu
{
    /// <summary>Громкость музыки и звуков: два ползунка, значения хранятся на устройстве.</summary>
    public sealed class VolumeScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(900f, 507f);

        private Slider _music;
        private Slider _sfx;
        private TextMeshProUGUI _musicValue;
        private TextMeshProUGUI _sfxValue;

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_Volume");

            _music = AddRow("Громкость музыки", 146f, out _musicValue);
            _sfx = AddRow("Громкость звуков", 224f, out _sfxValue);
            _music.onValueChanged.AddListener(v =>
            {
                AudioSettings.SetMusic(v);
                _musicValue.text = Percent(v);
            });
            _sfx.onValueChanged.AddListener(v =>
            {
                AudioSettings.SetSfx(v);
                _sfxValue.text = Percent(v);
            });

            AddBack(L, 28f, 436f, 164f, 470f);
        }

        private Slider AddRow(string label, float y, out TextMeshProUGUI value)
        {
            TextMeshProUGUI caption = MenuUi.Text(Root, "Label", label, 38f, MenuUi.Light, TextAlignmentOptions.MidlineLeft);
            L.Place(caption.rectTransform, 256f, y, 540f, y + 22f);

            value = MenuUi.Text(Root, "Value", string.Empty, 34f, MenuUi.Teal, TextAlignmentOptions.MidlineRight);
            L.Place(value.rectTransform, 560f, y, 640f, y + 22f);

            Slider slider = MenuUi.MakeSlider(Root, "Slider", 52f);
            L.Place((RectTransform)slider.transform, 256f, y + 24f, 640f, y + 46f);
            return slider;
        }

        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        protected override void OnBeforeShow()
        {
            _music.SetValueWithoutNotify(AudioSettings.MusicVolume);
            _sfx.SetValueWithoutNotify(AudioSettings.SfxVolume);
            _musicValue.text = Percent(AudioSettings.MusicVolume);
            _sfxValue.text = Percent(AudioSettings.SfxVolume);
        }

        protected override void OnBeforeHide()
        {
            AudioSettings.Save();
        }
    }
}

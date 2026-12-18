using NUnit.Framework;
using RoadCombat.Presentation;
using RoadCombat.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace RoadCombat.Tests.EditMode
{
    public sealed class VehicleTuningPanelTests
    {
        private GameObject root;
        private VehicleTuningPanel tune;
        private RaycastVehicle car;

        private static GameObject Child(Transform parent)
        {
            var child = new GameObject("UI", typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Tune");
            tune = root.AddComponent<VehicleTuningPanel>();
            car = Child(root.transform).AddComponent<RaycastVehicle>();
            tune.vehicleBehaviour = car;
            tune.toggleButton = Child(root.transform);
            tune.toggleButton.AddComponent<Button>();
            tune.panel = Child(root.transform);
            ((RectTransform)tune.panel.transform).sizeDelta = new Vector2(640f, 340f);
            tune.pageButton = Child(tune.panel.transform).AddComponent<Button>();
            tune.resetButton = Child(tune.panel.transform).AddComponent<Button>();
            tune.vehiclePage = Child(tune.panel.transform);
            var row = Child(tune.vehiclePage.transform);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(0f, -8f);
            rect.sizeDelta = new Vector2(640f, 52f);
            Child(row.transform).AddComponent<Text>();
            tune.fallGravityValue = Child(row.transform).AddComponent<Text>();
            tune.fallGravitySlider = Child(row.transform).AddComponent<Slider>();
            car.driveSettings = new DriveSettings { abs = 0.25f };
            tune.Initialize();
            tune.toggleButton.GetComponent<Button>().onClick.Invoke();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        private void AssertAboveButtons(RectTransform rect)
        {
            // SceneBuilderKit reserves the bottom 72 units for Reset and Next.
            Assert.That(rect.anchoredPosition.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(rect.anchoredPosition.x + rect.sizeDelta.x, Is.LessThanOrEqualTo(640f));
            Assert.That(rect.anchoredPosition.y, Is.LessThanOrEqualTo(0f));
            Assert.That(rect.sizeDelta.y - rect.anchoredPosition.y, Is.LessThanOrEqualTo(268f));
        }

        [Test]
        public void DrivePage_ChangesBiasAndDifferentialIndependently()
        {
            tune.pageButton.onClick.Invoke();
            tune.pageButton.onClick.Invoke();
            var sliders = tune.panel.GetComponentsInChildren<Slider>();
            Assert.That(sliders, Has.Length.EqualTo(4));
            sliders[0].value = 0.65f;
            sliders[1].value = 0.3f;
            sliders[2].value = 0.45f;
            sliders[3].value = 1f;
            Assert.That(car.driveSettings.driftBias, Is.EqualTo(0.45f));
            Assert.That(car.driveSettings.differential, Is.EqualTo(DifferentialMode.TractionBrake));
            Assert.That(car.driveSettings.rearBias, Is.EqualTo(0.65f));
            Assert.That(car.driveSettings.differentialStrength, Is.EqualTo(0.3f));
        }

        [Test]
        public void WheelPage_ShowsFourRowsWithLiveUnitsAndReturnsToVehicle()
        {
            for (int i = 0; i < 3; i++) tune.pageButton.onClick.Invoke();
            tune.RefreshTelemetry();
            var labels = tune.panel.GetComponentsInChildren<Text>();
            Assert.That(labels, Has.Length.EqualTo(25));
            foreach (var label in labels) AssertAboveButtons(label.rectTransform);
            Assert.That(labels[1].text, Is.EqualTo("Travel mm"));
            Assert.That(labels[2].text, Is.EqualTo("Slip %"));
            Assert.That(labels[3].text, Is.EqualTo("Nm"));
            Assert.That(labels[4].text, Is.EqualTo("Steer deg"));
            for (int i = 0; i < 4; i++)
                Assert.That(labels[5 + i * 5 + 3].text, Is.EqualTo("0"));
            tune.pageButton.onClick.Invoke();
            Assert.That(tune.vehiclePage.activeSelf, Is.True);
        }

        [Test]
        public void DrivingAids_AcceptFractionalChangesAndResetToVehicleSettings()
        {
            tune.pageButton.onClick.Invoke();
            var sliders = tune.panel.GetComponentsInChildren<Slider>();
            Assert.That(sliders, Has.Length.EqualTo(4));
            foreach (var slider in sliders)
            {
                AssertAboveButtons((RectTransform)slider.transform.parent);
                Assert.That(slider.minValue, Is.Zero);
                Assert.That(slider.maxValue, Is.EqualTo(1f));
                Assert.That(slider.wholeNumbers, Is.False);
            }
            sliders[0].value = 0.75f;
            Assert.That(car.driveSettings.abs, Is.EqualTo(0.75f));
            tune.resetButton.onClick.Invoke();
            Assert.That(car.driveSettings.abs, Is.EqualTo(0.25f));
            Assert.That(sliders[0].value, Is.EqualTo(0.25f));
        }
    }
}

using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace WonderGlobes.Tests
{
    public sealed class OrderTests
    {
        private WorkshopCatalog catalog;
        private GlobeAssembly assembly;

        [SetUp]
        public void Load()
        {
            catalog = AssetDatabase.LoadAssetAtPath<WorkshopCatalog>("Assets/WonderGlobes/workshopAssets/data/orders.asset");
            Assert.That(catalog, Is.Not.Null);
            catalog.Validate(catalog.parts.Length);
            assembly = new GlobeAssembly();
        }

        [TestCase(0, "cottage", "spruce", "snow", null)]
        [TestCase(0, "cottage", "two-pines", "snow", "flicker")]
        [TestCase(1, "cottage", "spruce", "snow", "flicker")]
        [TestCase(1, "cottage", "two-pines", "snow", "flicker")]
        [TestCase(2, "lighthouse", "dune", "sand", null)]
        [TestCase(2, "lighthouse", "rocks", "night", null)]
        [TestCase(3, "watch", "constellation", "night", null)]
        [TestCase(3, "watch", "spruce", "snow", null)]
        public void ThematicAlternativesPass(int order, string center, string accent, string fill, string light)
        {
            Assemble(center, accent, fill, light);
            var wish = catalog.wishes[order];
            Assert.That(OrderEvaluator.Match(wish, assembly, false).Accepted, Is.True);
            if (!string.IsNullOrEmpty(wish.clarification))
                Assert.That(OrderEvaluator.Match(wish, assembly, true).Accepted, Is.True);
        }

        [Test]
        public void EmptyAndPartialGlobeCannotSeal()
        {
            Assert.That(OrderEvaluator.Match(catalog.wishes[0], assembly, false).Accepted, Is.False);
            Wear("walnut");
            Wear("cottage");
            assembly.Seal();
            Assert.That(assembly.Closed, Is.False);
            Assert.That(assembly.CanRemove(Slot.Base), Is.False);
        }

        [TestCase("cottage", "spruce", "snow")]
        [TestCase("lighthouse", "rocks", "sand")]
        public void ViktorAcceptsAnyCompleteGlobe(string center, string accent, string fill)
        {
            var wish = catalog.openingWish;
            Assert.That(wish.portrait, Is.Not.Null);
            Assert.That(OrderEvaluator.Match(wish, assembly, false).Accepted, Is.False);
            Assemble(center, accent, fill);
            assembly.Seal();
            Assert.That(assembly.Closed, Is.True);
            var result = OrderEvaluator.Match(wish, assembly, false);
            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Feedback, Is.EqualTo("Ого… Это… ужасно! Ты меня не одолеешь!"));
        }

        [Test]
        public void InvalidSlotAndSealedGlobePreserveContents()
        {
            Assert.That(assembly.CanPlace(Part("cottage"), Slot.Center), Is.False);
            Assemble("cottage", "spruce", "snow");
            Assert.That(assembly.CanPlace(Part("lighthouse"), Slot.Accent), Is.False);
            assembly.Seal();
            Assert.That(assembly.Closed, Is.True);
            Assert.That(assembly.CanPlace(Part("lighthouse"), Slot.Center), Is.False);
            Assert.That(assembly.CanRemove(Slot.Accent), Is.False);
            Assert.That(assembly[Slot.Center], Is.SameAs(Part("cottage")));
        }

        [Test]
        public void MismatchNamesTheFirstMissingTheme()
        {
            Assemble("cottage", "rocks", "snow");
            var feedback = OrderEvaluator.Match(catalog.wishes[0], assembly, false);
            Assert.That(feedback.Accepted, Is.False);
            Assert.That(feedback.Feedback, Does.Contain("лес"));
        }

        [Test]
        public void WarmLightChangesTheNostalgicOrder()
        {
            Assemble("cottage", "spruce", "snow", "steady");
            var wish = catalog.wishes[1];
            Assert.That(OrderEvaluator.Match(wish, assembly, false).Feedback, Does.Contain("тёплый свет"));
            Assert.That(assembly.Place(Part("flicker"), Slot.Light), Is.SameAs(Part("steady")));
            Assert.That(OrderEvaluator.Match(wish, assembly, false).Accepted, Is.True);
        }

        [Test]
        public void WaterIsExcludedWithOrWithoutClarification()
        {
            Assemble("lighthouse", "rocks", "tide");
            var wish = catalog.wishes[2];
            Assert.That(OrderEvaluator.Match(wish, assembly, false).Feedback, Is.EqualTo(wish.exclusionFeedback));
            Assert.That(OrderEvaluator.Match(wish, assembly, true).Accepted, Is.False);
            assembly.Pour(Part("sand"), .22f);
            Assert.That(OrderEvaluator.Match(wish, assembly, true).Accepted, Is.True);
            Assert.That(assembly.FillingAmount, Is.EqualTo(.22f));
        }

        [Test]
        public void PourRespectsBaseSealAndCapacityAndCanBeCleared()
        {
            var snow = Part("snow");
            assembly.Pour(snow, .7f);
            Assert.That(assembly.FillingAmount, Is.Zero);
            Wear("walnut");
            Wear("cottage");
            Wear("spruce");
            assembly.Pour(snow, .2f);
            assembly.Pour(snow, .1f);
            Assert.That(assembly.FillingAmount, Is.EqualTo(.3f).Within(.0001f));
            assembly.Pour(snow, 3f);
            Assert.That(assembly.FillingAmount, Is.EqualTo(1f));
            assembly.Seal();
            assembly.Pour(Part("sand"), .4f);
            Assert.That(assembly[Slot.Filling], Is.SameAs(snow));
            assembly.Open();
            assembly.Remove(Slot.Filling);
            Assert.That(assembly.FillingAmount, Is.Zero);
        }

        private void Assemble(string center, string accent, string filling, string light = null)
        {
            Wear("walnut");
            Wear(center);
            Wear(accent);
            Wear(filling);
            if (light != null) Wear(light);
        }

        private Part Part(string id) => catalog.parts.Single(part => part.id == id);

        private void Wear(string id)
        {
            var part = Part(id);
            assembly.Place(part, part.slot);
        }
    }
}

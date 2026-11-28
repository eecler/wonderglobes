using System;
using UnityEngine;

namespace WonderGlobes
{
    public enum Slot { Base, Center, Accent, Filling, Light }

    [Flags]
    public enum Theme
    {
        None = 0,
        Home = 1 << 0,
        Forest = 1 << 1,
        Snow = 1 << 2,
        Lighthouse = 1 << 3,
        Shore = 1 << 4,
        Sea = 1 << 5,
        Moon = 1 << 6,
        Sky = 1 << 7,
        Night = 1 << 8,
        Flickering = 1 << 9,
        Steady = 1 << 10,
        Warm = 1 << 11,
        Sand = 1 << 12,
        Clock = 1 << 13
    }

    [Serializable]
    public sealed class Part
    {
        public string id;
        public string label;
        public Slot slot;
        public Theme themes;
        public GameObject prefab;
        public Color tint = Color.white;
    }

    [Serializable]
    public struct Requirement
    {
        public Slot slot;
        public Theme anyOf;
        [TextArea] public string feedback;
    }

    [Serializable]
    public sealed class Wish
    {
        public string title;
        public string visitor;
        public Sprite portrait;
        [TextArea] public string introduction;
        [TextArea] public string request;
        [TextArea] public string notebook;
        public Requirement[] requirements;
        public Theme excluded;
        [TextArea] public string exclusionFeedback;
        [TextArea] public string clarification;
        public Theme interruptOnFill;
        [TextArea] public string revision;
        [TextArea] public string revisedNote;
        public Requirement[] revisedRequirements;
        [TextArea] public string success;
    }

    [CreateAssetMenu(menuName = "Wonder Globes/Workshop Catalog")]
    public sealed class WorkshopCatalog : ScriptableObject
    {
        public Part[] parts;
        public Wish openingWish;
        public Wish[] wishes;

        public void Validate(int shelfCapacity)
        {
            if (parts == null || parts.Length > shelfCapacity || wishes == null || wishes.Length == 0)
                throw new InvalidOperationException("The workshop catalog needs shelf positions and at least one wish.");

            var ids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part == null || string.IsNullOrWhiteSpace(part.id) || !ids.Add(part.id))
                    throw new InvalidOperationException($"Workshop part {i + 1} needs a unique identifier.");
                if (part.prefab == null || !part.prefab.TryGetComponent<WorkshopTarget>(out _))
                    throw new InvalidOperationException($"Workshop part '{part.id}' needs a prefab with a WorkshopTarget.");
            }

            if (!string.IsNullOrWhiteSpace(openingWish?.request))
                ValidateWish(openingWish, true);
            foreach (var wish in wishes)
                ValidateWish(wish, false);
        }

        private void ValidateWish(Wish wish, bool allowAnyGlobe)
        {
            if (wish == null || string.IsNullOrWhiteSpace(wish.request))
                throw new InvalidOperationException("Every wish needs a request.");
            if (!allowAnyGlobe || wish.requirements?.Length > 0)
                ValidateRules(wish.requirements);
            if (!string.IsNullOrWhiteSpace(wish.revision) || !string.IsNullOrWhiteSpace(wish.clarification))
                ValidateRules(wish.revisedRequirements);
        }

        private void ValidateRules(Requirement[] requirements)
        {
            if (requirements == null || requirements.Length == 0)
                throw new InvalidOperationException("Every wish needs matching rules.");

            foreach (var rule in requirements)
                if (!Array.Exists(parts, part => part.slot == rule.slot && (part.themes & rule.anyOf) != 0))
                    throw new InvalidOperationException($"The workshop has no {rule.slot} part for {rule.anyOf}.");
        }
    }

    public sealed class GlobeAssembly
    {
        private readonly Part[] content = new Part[5];

        public bool Closed { get; private set; }
        public float FillingAmount { get; private set; }
        public Part this[Slot slot] => content[(int)slot];
        public bool CanSeal => this[Slot.Base] != null && this[Slot.Center] != null &&
            this[Slot.Accent] != null && this[Slot.Filling] != null;

        public bool CanPlace(Part part, Slot slot)
        {
            return !Closed && part != null && part.slot == slot && (slot == Slot.Base || this[Slot.Base] != null);
        }

        public Part Place(Part part, Slot slot)
        {
            if (!CanPlace(part, slot))
                throw new InvalidOperationException("The piece does not fit in the selected slot.");

            var previous = content[(int)slot];
            content[(int)slot] = part;
            if (slot == Slot.Filling) FillingAmount = .5f;
            return previous;
        }

        public void Pour(Part part, float amount)
        {
            if (amount <= 0 || !CanPlace(part, Slot.Filling)) return;
            if (this[Slot.Filling] != part)
            {
                content[(int)Slot.Filling] = part;
                FillingAmount = 0f;
            }
            FillingAmount = Mathf.Clamp01(FillingAmount + amount);
        }

        public bool CanRemove(Slot slot)
        {
            return !Closed && this[slot] != null && (slot != Slot.Base ||
                (this[Slot.Center] == null && this[Slot.Accent] == null &&
                 this[Slot.Filling] == null && this[Slot.Light] == null));
        }

        public void Remove(Slot slot)
        {
            if (!CanRemove(slot)) return;
            content[(int)slot] = null;
            if (slot == Slot.Filling) FillingAmount = 0f;
        }

        public void Seal()
        {
            if (CanSeal)
                Closed = true;
        }

        public void Open() => Closed = false;

        public void Reset()
        {
            Array.Clear(content, 0, content.Length);
            Closed = false;
            FillingAmount = 0f;
        }
    }

    public readonly struct OrderResult
    {
        public bool Accepted { get; }
        public string Feedback { get; }

        public OrderResult(bool accepted, string feedback)
        {
            Accepted = accepted;
            Feedback = feedback;
        }
    }

    public static class OrderEvaluator
    {
        public static OrderResult Match(Wish wish, GlobeAssembly globe, bool revised)
        {
            if (!globe.CanSeal)
                return new OrderResult(false, "Шар ещё не собран. Нужны подставка, две фигурки и наполнитель.");

            for (int i = 0; i <= (int)Slot.Light; i++)
                if (globe[(Slot)i] is Part part && (part.themes & wish.excluded) != 0)
                    return new OrderResult(false, wish.exclusionFeedback);

            var requirements = revised ? wish.revisedRequirements : wish.requirements;
            foreach (var requirement in requirements ?? Array.Empty<Requirement>())
            {
                var part = globe[requirement.slot];
                if (part == null || (part.themes & requirement.anyOf) == 0)
                    return new OrderResult(false, requirement.feedback);
            }

            return new OrderResult(true, wish.success);
        }
    }
}

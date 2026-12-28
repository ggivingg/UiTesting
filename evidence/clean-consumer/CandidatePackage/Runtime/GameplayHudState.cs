using System;

namespace UiNity
{
    /// <summary>Immutable presentation snapshot supplied by a game-owned gameplay adapter.</summary>
    [Serializable]
    public struct GameplayHudState
    {
        public readonly float Health;
        public readonly float MaxHealth;
        public readonly string HealthLabel;
        public readonly float Resource;
        public readonly float MaxResource;
        public readonly string ResourceLabel;
        public readonly int Counter;
        public readonly string CounterLabel;
        public readonly string Objective;
        public readonly string ContextPrompt;
        public readonly bool HealthVisible;
        public readonly bool ResourceVisible;
        public readonly bool CounterVisible;
        public readonly bool ObjectiveVisible;
        public readonly bool ContextPromptVisible;

        public GameplayHudState(float health, float maxHealth, string healthLabel,
            float resource, float maxResource, string resourceLabel, int counter, string counterLabel,
            string objective, string contextPrompt, bool healthVisible = true, bool resourceVisible = true,
            bool counterVisible = true, bool objectiveVisible = true, bool contextPromptVisible = true)
        {
            MaxHealth = Math.Max(0f, maxHealth);
            Health = Clamp(health, 0f, MaxHealth);
            HealthLabel = healthLabel ?? "Health";
            MaxResource = Math.Max(0f, maxResource);
            Resource = Clamp(resource, 0f, MaxResource);
            ResourceLabel = resourceLabel ?? "Resource";
            Counter = Math.Max(0, counter);
            CounterLabel = counterLabel ?? "Items";
            Objective = objective ?? string.Empty;
            ContextPrompt = contextPrompt ?? string.Empty;
            HealthVisible = healthVisible;
            ResourceVisible = resourceVisible;
            CounterVisible = counterVisible;
            ObjectiveVisible = objectiveVisible;
            ContextPromptVisible = contextPromptVisible && !string.IsNullOrEmpty(ContextPrompt);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return min;
            return Math.Max(min, Math.Min(max, value));
        }
    }

    /// <summary>Game-owned source of live, change-driven HUD data. It contains no game logic.</summary>
    public interface IGameplayHudAdapter
    {
        GameplayHudState CurrentState { get; }
        event Action<GameplayHudState> StateChanged;
    }
}

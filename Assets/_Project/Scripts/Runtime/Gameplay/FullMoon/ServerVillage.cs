using System;
using BaseGame.Core;
using BaseGame.Rules.FullMoon;
using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>A game of Full Moon that the room server runs. It only knows what the server sent this player.</summary>
    public sealed class ServerVillage : IVillage
    {
        private readonly IRoomLink link;

        public ServerVillage(IRoomLink link, MoonView first)
        {
            this.link = link ?? throw new ArgumentNullException(nameof(link));
            Take(first);
        }

        public MoonView View { get; private set; }
        public float TimeLeft { get; private set; }
        public event Action OnChanged;
        public event Action<MoonSaid> OnSaid;

        /// <summary>The server sent something new.</summary>
        public void Take(MoonView view)
        {
            View = view;
            TimeLeft = view.left / 1000f;
            OnChanged?.Invoke();
        }

        public void Hear(MoonSaid said) => OnSaid?.Invoke(said);
        public void Pick(int target) => link.PickInMoon(target);
        public void WantVote() => link.WantMoonVote();
        public void Say(MoonLine line, int about) => link.SayInMoon(line, about);
        public void Tick(float deltaTime) => TimeLeft = Mathf.Max(0f, TimeLeft - deltaTime);
    }
}

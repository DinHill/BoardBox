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
        private readonly Func<double> clock;
        private double endsAt;

        /// <param name="clock">Seconds that also pass while the browser tab sleeps. Null for the real ones.</param>
        public ServerVillage(IRoomLink link, MoonView first, Func<double> clock = null)
        {
            this.link = link ?? throw new ArgumentNullException(nameof(link));
            this.clock = clock ?? (() => Time.realtimeSinceStartupAsDouble);
            Take(first);
        }

        public MoonView View { get; private set; }
        public float TimeLeft => Mathf.Max(0f, (float)(endsAt - clock()));

        /// <summary>Who can read what you write now. The room server has the same rule.</summary>
        public ChatGroup Audience => View.Phase == MoonPhase.Over ? ChatGroup.Everyone
            : !View.IsAlive ? ChatGroup.Ghosts
            : View.Phase == MoonPhase.Night && View.YourRole == MoonRole.Wolf ? ChatGroup.Wolves : ChatGroup.Everyone;

        /// <summary>By night the village cannot talk.</summary>
        public bool IsAsleep => View.Phase == MoonPhase.Night && View.IsAlive && View.YourRole != MoonRole.Wolf;
        public event Action OnChanged;
        public event Action<MoonSaid> OnSaid;

        /// <summary>The server sent something new.</summary>
        public void Take(MoonView view)
        {
            View = view;
            endsAt = clock() + view.left / 1000.0;
            OnChanged?.Invoke();
        }

        public void Hear(MoonSaid said) => OnSaid?.Invoke(said);
        public void Pick(int target) => link.PickInMoon(target);
        public void WantVote() => link.WantMoonVote();
        public void Say(MoonLine line, int about) => link.SayInMoon(line, about);

        /// <summary>Nothing to do: the server moves the game on.</summary>
        public void Tick(float deltaTime) { }
    }
}

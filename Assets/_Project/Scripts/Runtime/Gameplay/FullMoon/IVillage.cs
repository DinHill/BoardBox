using System;
using BaseGame.Rules.FullMoon;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// A running game of Full Moon as this player sees it. The room server runs it when real people play together
    /// (<see cref="ServerVillage"/>), and this device when you practise against bots (<see cref="PracticeVillage"/>).
    /// </summary>
    public interface IVillage
    {
        /// <summary>What you may know now.</summary>
        MoonView View { get; }

        /// <summary>Seconds until this part of the day ends.</summary>
        float TimeLeft { get; }
        event Action OnChanged;

        /// <summary>Somebody used a talk button.</summary>
        event Action<MoonSaid> OnSaid;

        /// <summary>Chooses a player at night, or votes. <see cref="MoonGame.Skip"/> votes for nobody.</summary>
        void Pick(int target);

        /// <summary>You want to vote now. When everyone does, the talk ends.</summary>
        void WantVote();
        void Say(MoonLine line, int about);
        void Tick(float deltaTime);
    }
}

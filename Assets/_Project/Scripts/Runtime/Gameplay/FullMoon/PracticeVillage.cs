using System;
using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules;
using BaseGame.Rules.FullMoon;
using UnityEngine;

namespace BaseGame.Gameplay
{
    /// <summary>
    /// Full Moon against bots on this device, to learn the game. Nobody else can be given anything away here, so unlike
    /// in a real game the night ends soon after you did your part.
    /// </summary>
    public sealed class PracticeVillage : IVillage
    {
        private const int You = 0;

        private readonly MatchTiming timing;
        private readonly float talk;
        private readonly Pcg32 random;
        private readonly float[] acts;

        /// <param name="players">You first. Everyone else is played by a bot.</param>
        /// <param name="talkSeconds">How long the village may talk.</param>
        /// <param name="roles">Null to deal. Tests choose them.</param>
        public PracticeVillage(IReadOnlyList<DraftPlayer> players, MatchTiming timing, float talkSeconds, ulong seed, IReadOnlyList<MoonRole> roles = null,
            MoonDeck? deck = null)
        {
            this.timing = timing;
            talk = talkSeconds;
            random = new Pcg32(seed);
            acts = new float[players.Count];
            Game = new MoonGame(roles ?? MoonGame.Deal(players.Count, random.Next, deck), random.Next);
            View = new MoonView { players = new MoonSeatView[players.Count] };
            for (int seat = 0; seat < players.Count; seat++)
                View.players[seat] = new MoonSeatView { id = players[seat].Id, name = players[seat].Name, avatar = players[seat].Avatar, bot = seat != You };
            StartPhase();
        }

        /// <summary>Holds every secret: the screen only reads <see cref="View"/>.</summary>
        public MoonGame Game { get; }
        public MoonView View { get; }
        public float TimeLeft { get; private set; }
        public event Action OnChanged;
        public event Action<MoonSaid> OnSaid;

        public void Pick(int target)
        {
            if (!Game.Pick(You, target)) return;
            if (Game.Phase == MoonPhase.Night || (Game.Phase is MoonPhase.Match or MoonPhase.Shot or MoonPhase.Potions && !CanAct()))
                Hurry(timing.MoonAfterPick);
            Changed();
        }

        public void WantVote()
        {
            if (Game.WantVote(You)) Changed();
        }

        public void Say(MoonLine line, int about) => Say(new MoonSaid(You, line, about));

        public void Tick(float deltaTime)
        {
            if (Game.Phase == MoonPhase.Over) return;
            TimeLeft -= deltaTime;
            bool acted = false;
            for (int seat = 1; seat < acts.Length; seat++)
            {
                if (acts[seat] <= 0f || (acts[seat] -= deltaTime) > 0f) continue;
                Act(seat);
                acted = true;
            }
            if (TimeLeft > 0f)
            {
                if (acted) Changed();
                return;
            }
            // Nobody loses their turn because you were quick.
            for (int seat = 1; seat < acts.Length; seat++)
            {
                if (acts[seat] <= 0f) continue;
                acts[seat] = 0f;
                Act(seat);
            }
            Game.Next();
            StartPhase();
            OnChanged?.Invoke();
        }

        private void Say(MoonSaid said)
        {
            if (Game.Say(said)) OnSaid?.Invoke(said);
        }

        private void Act(int seat)
        {
            if (!Game.Alive[seat] && Game.Phase != MoonPhase.Shot) return;
            if (Game.Phase == MoonPhase.Talk)
            {
                Game.WantVote(seat);
                MoonSaid? said = MoonBot.Say(Game, seat, random.Next);
                if (said.HasValue) Say(said.Value);
                return;
            }
            int target = MoonBot.Pick(Game, seat, random.Next);
            if (target != MoonGame.None) Game.Pick(seat, target);
        }

        private void Changed()
        {
            // Talk and vote end early when nobody has anything left to do.
            if (Game.Phase is MoonPhase.Talk or MoonPhase.Vote)
            {
                bool isAllIn = true;
                for (int seat = 0; seat < Game.Players && isAllIn; seat++)
                    isAllIn = !Game.Alive[seat] || (Game.Phase == MoonPhase.Talk ? Game.Ready[seat] : Game.Picks[seat] != MoonGame.None);
                if (isAllIn) Hurry(timing.MoonAllIn);
            }
            Game.Show(View, You);
            OnChanged?.Invoke();
        }

        private void StartPhase()
        {
            Game.Show(View, You);
            TimeLeft = Game.Phase switch
            {
                MoonPhase.Roles => timing.MoonRoles,
                MoonPhase.Night => CanAct() ? timing.MoonNight : timing.MoonShortNight,
                MoonPhase.Match => CanAct() ? 18f : timing.MoonShortNight,
                MoonPhase.Potions => CanAct() ? 16f : timing.MoonShortNight,
                MoonPhase.Shot => CanAct() ? 12f : timing.MoonShortNight,
                MoonPhase.Talk => talk,
                MoonPhase.Vote => timing.MoonVote,
                MoonPhase.Over => 0f,
                _ => timing.MoonNews
            };
            bool isActive = Game.Phase is MoonPhase.Night or MoonPhase.Match or MoonPhase.Potions or MoonPhase.Shot or MoonPhase.Talk or MoonPhase.Vote;
            for (int seat = 1; seat < acts.Length; seat++)
                acts[seat] = isActive ? Mathf.Lerp(timing.MoonBotShortest, timing.MoonBotLongest, random.Next(101) / 100f) : 0f;
        }

        private bool CanAct()
        {
            if (Game.CanPick(You, MoonGame.Heal)) return true;
            for (int target = 0; target < Game.Players; target++)
            {
                if (Game.CanPick(You, target)) return true;
            }
            return false;
        }

        private void Hurry(float seconds) => TimeLeft = Mathf.Min(TimeLeft, seconds);
    }
}

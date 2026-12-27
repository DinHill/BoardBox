// Seeded rule comparisons, independent of the editor. No clock, player trades or auction bids.
using System;
using System.Linq;
using BaseGame.Rules;
using BaseGame.Rules.FullMoon;
using BaseGame.Rules.HomeStretch;
using BaseGame.Rules.BillionStreet;
using BaseGame.Rules.ShortFuse;
using BaseGame.Rules.LastCard;
using BaseGame.Rules.FiveInARow;

int count = args.Length == 0 ? 1000 : int.Parse(args[0]);
if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
void Check(bool ok, ulong seed)
{
    if (!ok) throw new Exception($"Illegal move or stalled match on seed {seed}");
}
string Shares(int[] wins) => string.Join("/", wins.Select(w => (100.0 * w / wins.Sum()).ToString("F1")));
Console.WriteLine($"Seeds 1..{count}");
foreach (int horses in new[] { 4, 2 })
{
    int[] wins = new int[3];
    for (ulong seed = 1; seed <= (ulong)count; seed++)
    {
        var g = new HomeStretchGame(new HomeStretchConfig { IsVietnamese = true, Horses = horses }, 3, seed);
        for (int i = 0; !g.IsOver; i++)
            Check(i < 20000 && g.Apply(HomeStretchBot.Choose(g, g.State.Turn)), seed);
        wins[g.State.Winner]++;
    }
    Console.WriteLine($"Race {horses} horses: {Shares(wins)}");
}
foreach (int cap in new[] { 20, 30, 24 })
foreach (bool side in new[] { true, false })
{
    var config = new BillionStreetConfig { HasTrading = cap != 20, RoundCap = cap, WinBySide = side };
    int[] wins = new int[4];
    int outs = 0, wait = 0, sideWins = 0, rounds = 0;
    for (ulong seed = 1; seed <= (ulong)count; seed++)
    {
        var g = new BillionStreetGame(config, 4, seed);
        int first = 0;
        for (int i = 0; !g.IsOver; i++)
        {
            Check(i < 10000 && g.Apply(BillionStreetBot.Choose(g, g.Decider)), seed);
            if (first == 0 && g.State.OutOrder.Count > 0) first = g.State.Round;
        }
        if (first > 0) { outs++; wait += g.State.Round - first; }
        if (g.State.Win == StreetWin.Side) sideWins++;
        rounds += g.State.Round;
        wins[g.State.Winner]++;
    }
    Console.WriteLine($"Street {cap} side={side}: {Shares(wins)} side wins {sideWins} out {outs} mean rounds {(double)rounds/count:F2} first out wait {(double)wait/outs:F2}");
}
foreach (int big in new[] { 6, 5 })
foreach (int spare in new[] { 1, 2 })
{
    var config = new ShortFuseConfig { BigTable = big };
    config.SpareBuckets[3] = spare;
    int cards = 0, turns = 0, watching = 0;
    for (ulong seed = 1; seed <= (ulong)count; seed++)
    {
        var g = new ShortFuseGame(config, 5, seed);
        var rng = new Pcg32(seed + 77);
        cards = g.State.Deck.Count;
        int first = -1;
        for (int i = 0; !g.IsOver; i++)
        {
            Check(i < 5000, seed);
            if (g.State.Step == ShortFuseStep.Window)
            {
                int who = Enumerable.Range(0, 5).Where(s => ShortFuseBot.WantsNoWay(g, s, rng)).DefaultIfEmpty(-1).First();
                if (who < 0 || !g.Apply(new ShortFuseMove(who, ShortFuseAction.NoWay)) || rng.Next(3) == 0)
                    Check(g.Apply(new ShortFuseMove(ShortFuseState.None, ShortFuseAction.CloseWindow)), seed);
                continue;
            }
            foreach (int ghost in g.State.Out.ToArray())
                g.Apply(new ShortFuseMove(ghost, ShortFuseAction.Vote, target: ShortFuseBot.VoteFor(g, rng)));
            Check(g.Apply(ShortFuseBot.Choose(g, g.Decider, rng)), seed);
            if (first < 0 && g.State.Out.Count > 0) first = g.State.TurnsTaken;
        }
        turns += g.State.TurnsTaken;
        watching += g.State.TurnsTaken - first;
    }
    Console.WriteLine($"Fuse big={big} spare={spare}: risk 4/{cards}, turns {(double)turns/count:F2}, first out wait {(double)watching/count:F2}");
}
for (ulong seed = 1; seed <= (ulong)count; seed++)
{
    var g = new LastCardGame(new LastCardConfig(), 8, seed);
    Check(g.Config.MaxTurns == 400, seed);
    for (int i = 0; !g.IsRoundOver; i++)
        Check(i < 10000 && g.Apply(LastCardBot.Choose(g, g.State.Turn)), seed);
}
Console.WriteLine("Last Card: all eight-seat rounds completed, limit 400");

for (int n = 5; n <= 8; n++)
{
    int village = 0;
    for (ulong seed = 1; seed <= (ulong)count; seed++)
    {
        var rng = new Pcg32(seed);
        var g = new MoonGame(MoonGame.Deal(n, rng.Next), rng.Next);
        for (int i = 0; g.Phase != MoonPhase.Over; i++)
        {
            Check(i < 400, seed);
            for (int seat = 0; seat < n; seat++)
            {
                var said = MoonBot.Say(g, seat, rng.Next);
                if (said.HasValue) Check(g.Say(said.Value), seed);
                int pick = MoonBot.Pick(g, seat, rng.Next);
                if (pick != MoonGame.None) Check(g.Pick(seat, pick), seed);
            }
            g.Next();
        }
        if (g.Winner == MoonRole.Villager) village++;
    }
    Console.WriteLine($"Moon {n} village wins {village}/{count}");
}
foreach (bool fixedQueue in new[] { true, false })
{
    int[] wins = new int[8];
    for (ulong seed = 1; seed <= (ulong)count; seed++)
    {
        var g = new FiveInARowGame(new FiveInARowConfig(), 8, seed, fixedQueue);
        var bot = new FiveInARowBot(g.Config, seed ^ 0x2545F4914F6CDD1DUL);
        for (int i = 0; !g.IsOver; i++)
        {
            Check(i < 10000, seed);
            if (g.State.Step == FiveInARowStep.BetweenGames) Check(g.StartNext(), seed);
            else Check(g.Place(g.Decider, bot.Choose(g.State.Board, g.State.Turn, FiveInARowLevel.Normal)), seed);
        }
        wins[g.State.GameWinner]++;
    }
    Console.WriteLine($"Row fixed={fixedQueue}: {Shares(wins)}");
}
int openers = 0, draws = 0, hardGames = Math.Min(count, 60);
for (ulong seed = 1; seed <= (ulong)hardGames; seed++)
{
    var g = new FiveInARowGame(new FiveInARowConfig { WinsNeeded = 1, DrawLimit = 1 }, 2, seed);
    var bot = new FiveInARowBot(g.Config, seed + 1000);
    while (!g.IsOver) Check(g.Place(g.Decider, bot.Choose(g.State.Board, g.State.Turn, FiveInARowLevel.Hard)), seed);
    if (g.State.GameWinner == g.State.Playing[0]) openers++;
    if (g.State.GameWinner < 0) draws++;
}
Console.WriteLine($"Hard: X wins {openers}/{hardGames}, draws {draws}");

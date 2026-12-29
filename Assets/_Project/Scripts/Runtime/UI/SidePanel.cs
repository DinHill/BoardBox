using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Chat and voice for the room, on the right of the screen.</summary>
    public sealed class SidePanel
    {
        private const int MaxLines = 60;
        private const int FocusMs = 60;

        private readonly UIService ui;
        private readonly DraftRoom room;
        private readonly IRoomLink link;
        private readonly SegmentedChoice tabs;
        private readonly VisualElement chatPage;
        private readonly VisualElement voicePage;
        private readonly VisualElement empty;
        private readonly Label emptyText;
        private readonly Label emptyKey;
        private readonly Button invite;
        private readonly VisualElement entryRow;
        private readonly VisualElement voiceRow;
        private readonly ScrollView messages;
        private readonly ScrollView phrases;
        private readonly ScrollView emotes;
        private readonly Button quickSwitch;
        private readonly Button askAge;
        private readonly Button send;
        private readonly Label status;
        private readonly ScrollView people;
        private readonly TextField entry;
        private readonly Button voiceMain;
        private readonly Button voiceLeave;
        private readonly List<PersonRow> rows = new List<PersonRow>();
        private ChatGroup writtenFor;

        public SidePanel(UIService ui, VisualElement root)
        {
            this.ui = ui;
            room = ui.Room;
            link = ui.Link;
            tabs = root.Q<SegmentedChoice>("tabs");
            chatPage = root.Q("chat-page");
            voicePage = root.Q("voice-page");
            messages = root.Q<ScrollView>("messages");
            people = root.Q<ScrollView>("people");
            entry = root.Q<TextField>("entry");
            voiceMain = root.Q<Button>("voice-main");
            voiceLeave = root.Q<Button>("voice-leave");

            empty = root.Q("chat-empty");
            emptyText = root.Q<Label>("empty-text");
            emptyKey = root.Q<Label>("empty-key");
            invite = root.Q<Button>("empty-invite");
            invite.clicked += ui.Invite;
            emptyKey.text = UiText.ChatKey;
            if (Application.isMobilePlatform) Show(emptyKey, false);
            entryRow = root.Q("entry-row");
            voiceRow = root.Q("voice-row");
            phrases = root.Q<ScrollView>("phrases");
            emotes = root.Q<ScrollView>("emotes");
            quickSwitch = root.Q<Button>("quick-switch");
            askAge = root.Q<Button>("ask-age");
            send = root.Q<Button>("send");
            status = root.Q<Label>("chat-status");

            tabs.SetChoices(new[] { "Chat", "Voice" }, 0);
            tabs.OnPicked += index =>
            {
                ShowVoice(index == 1);
                ui.ReadChat();
            };
            root.Q<Button>("close").clicked += () => ui.KeepSideOpen(false);

            for (int i = 0; i < UiText.QuickPhrases.Length; i++) AddQuick(phrases, i, "phrase").text = UiText.QuickPhrases[i];
            for (int i = 0; i < UiText.Emotes.Length; i++)
            {
                Button emote = AddQuick(emotes, UiText.QuickPhrases.Length + i, "emote");
                emote.AddToClassList("emote-" + UiText.Emotes[i]);
                emote.tooltip = UiText.Emotes[i];
            }
            quickSwitch.clicked += () => ShowEmotes(emotes.style.display == DisplayStyle.None);
            ShowEmotes(false);

            entry.textEdition.placeholder = "Say something";
            entry.RegisterCallback<KeyDownEvent>(key =>
            {
                if (key.keyCode is KeyCode.Return or KeyCode.KeypadEnter) SendEntry();
            }, TrickleDown.TrickleDown);
            entry.RegisterValueChangedCallback(change =>
            {
                if (string.IsNullOrEmpty(change.previousValue)) writtenFor = ui.ChatAudience;
            });
            send.clicked += SendEntry;
            askAge.clicked += () => ui.WithAge(() => entry.Focus());

            voiceMain.clicked += ui.ToggleVoice;
            voiceLeave.clicked += ui.Voice.Leave;
            link.OnMessage += AddLine;
            link.OnStatusChanged += _ => RefreshStatus();
            room.OnChanged += RefreshPeople;
            ui.Voice.OnChanged += RefreshPeople;
            ShowVoice(false);
            RefreshAge();
            RefreshStatus();
        }

        /// <summary>True when the voice list is showing instead of the chat.</summary>
        public bool IsOnVoice { get; private set; }

        public void ShowVoice(bool voice)
        {
            IsOnVoice = voice;
            tabs.Select(voice ? 1 : 0);
            chatPage.style.display = voice ? DisplayStyle.None : DisplayStyle.Flex;
            voicePage.style.display = voice ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Under 13, only quick chat is left. Before the age question, the text field is a button that asks it.</summary>
        public void RefreshAge()
        {
            AgeGroup age = AgeAnswer.Current;
            Show(entryRow, age != AgeGroup.Under13);
            Show(voiceRow, age != AgeGroup.Under13);
            Show(askAge, age == AgeGroup.NotAsked);
            Show(entry, age == AgeGroup.GrownUp);
            Show(send, age == AgeGroup.GrownUp);
            // Hidden but still in the row, so the close button stays on the right.
            tabs.style.visibility = age == AgeGroup.Under13 ? Visibility.Hidden : Visibility.Visible;
            if (age == AgeGroup.Under13) ShowVoice(false);
        }

        /// <summary>In Full Moon, says who can read you now.</summary>
        public void RefreshAudience() => RefreshStatus();

        /// <summary>Empties the chat, for a new room.</summary>
        public void ClearChat()
        {
            messages.Clear();
            RefreshEmpty();
        }

        /// <summary>Puts the cursor in the text field, for people with a keyboard.</summary>
        public void FocusEntry()
        {
            if (Application.isMobilePlatform || AgeAnswer.Current != AgeGroup.GrownUp) return;
            // A moment later, so the key that opened the chat is not typed into it.
            entry.schedule.Execute(() => { if (ui.IsSideOpen && !IsOnVoice) entry.Focus(); }).StartingIn(FocusMs);
        }

        /// <summary>Before the first message: what the chat is for, and how to get somebody to talk to.</summary>
        public void RefreshEmpty()
        {
            bool isEmpty = messages.childCount == 0;
            Show(empty, isEmpty);
            Show(messages, !isEmpty);
            emptyText.text = ui.HasFriends() ? UiText.SayHi : UiText.NobodyHere;
            Show(invite, !ui.HasFriends());
        }

        public void Tick()
        {
            if (!IsOnVoice) return;
            foreach (PersonRow row in rows) row.RefreshSpeaking();
        }

        private Button AddQuick(ScrollView list, int number, string look)
        {
            var button = new Button(() => link.SendQuick(number, ui.ChatAudience));
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList(look);
            list.Add(button);
            return button;
        }

        private void ShowEmotes(bool show)
        {
            Show(emotes, show);
            Show(phrases, !show);
            quickSwitch.EnableInClassList("quick-switch--on", show);
        }

        private void RefreshStatus()
        {
            bool waiting = link.Status is RoomStatus.Connecting or RoomStatus.Reconnecting;
            string audience = ui.IsChatAsleep ? UiText.ChatAsleep : UiText.OnlyFor(ui.ChatAudience);
            status.text = waiting ? UiText.ChatReconnecting : audience;
            Show(status, waiting || audience.Length > 0);
            send.SetEnabled(!waiting);
        }

        private static void Show(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        private void SendEntry()
        {
            // While reconnecting, the line stays in the field to be sent later.
            if (string.IsNullOrWhiteSpace(entry.value) || link.Status != RoomStatus.Open) return;
            // The night ended while a wolf was writing: they look at it once more before the village reads it.
            if (writtenFor != ChatGroup.Everyone && writtenFor != ui.ChatAudience)
            {
                writtenFor = ui.ChatAudience;
                ui.Toast(UiText.SendAgain(writtenFor));
                return;
            }
            link.SendText(entry.value, ui.ChatAudience);
            entry.value = string.Empty;
            // Enter takes the focus away from the field: give it back so the next line can be typed.
            entry.schedule.Execute(() => entry.Focus());
        }

        private void AddLine(RoomMessage message)
        {
            ChatLine line;
            if (messages.childCount >= MaxLines)
            {
                line = (ChatLine)messages.ElementAt(0);
                line.RemoveFromHierarchy();
            }
            else line = new ChatLine();
            line.Show(message, room.ById(message.SenderId));
            messages.Add(line);
            // The new line has no size until the next layout.
            line.schedule.Execute(() => messages.ScrollTo(line)).ExecuteLater(30);
        }

        private void RefreshPeople()
        {
            int used = 0;
            foreach (DraftPlayer player in room.Players)
            {
                if (player.IsBot) continue;
                if (used == rows.Count)
                {
                    var row = new PersonRow(who => ui.SetMutedForMe(who, !who.IsMutedForMe), ui.SetPlayerVolume);
                    rows.Add(row);
                    people.Add(row);
                }
                rows[used++].Show(player);
            }
            for (int i = 0; i < rows.Count; i++) rows[i].style.display = i < used ? DisplayStyle.Flex : DisplayStyle.None;

            VoiceState state = ui.Voice.State;
            bool inVoice = state != VoiceState.Off;
            voiceMain.text = state == VoiceState.Off ? UiText.JoinVoice : state == VoiceState.Joining ? UiText.Joining : ui.Voice.IsMuted ? "Unmute" : "Mute";
            voiceMain.SetEnabled(state != VoiceState.Joining);
            voiceMain.EnableInClassList("btn--primary", !inVoice);
            voiceMain.EnableInClassList("btn--secondary", inVoice);
            voiceLeave.style.display = inVoice ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>One chat line, reused once the list is full.</summary>
        private sealed class ChatLine : VisualElement
        {
            private readonly AvatarView avatar = new AvatarView();
            private readonly Label sender = new Label();
            private readonly Label text = new Label();
            private readonly VisualElement picture = new VisualElement();
            private string shownEmote;

            public ChatLine()
            {
                AddToClassList("chat-line");
                var bubble = new VisualElement();
                bubble.AddToClassList("chat-line__bubble");
                sender.AddToClassList("chat-line__sender");
                text.AddToClassList("chat-line__text");
                // Players type this: never read it as markup.
                text.enableRichText = false;
                sender.enableRichText = false;
                bubble.Add(sender);
                bubble.Add(text);
                picture.AddToClassList("chat-line__emote");
                bubble.Add(picture);
                Add(avatar);
                Add(bubble);
            }

            public void Show(RoomMessage message, DraftPlayer from)
            {
                bool system = message.Kind == RoomMessageKind.System;
                bool mine = from != null && from.IsYou;
                EnableInClassList("chat-line--system", system);
                EnableInClassList("chat-line--mine", mine);
                avatar.style.display = system || mine ? DisplayStyle.None : DisplayStyle.Flex;
                string group = UiText.GroupOf(message.Group);
                sender.style.display = system || (mine && group.Length == 0) ? DisplayStyle.None : DisplayStyle.Flex;
                EnableInClassList("chat-line--hidden", message.Kind == RoomMessageKind.Hidden);
                text.text = UiText.LineOf(message);
                if (shownEmote != null) picture.RemoveFromClassList("emote-" + shownEmote);
                shownEmote = message.Kind == RoomMessageKind.Quick ? UiText.EmoteOf(message.Quick) : null;
                if (shownEmote != null) picture.AddToClassList("emote-" + shownEmote);
                SidePanel.Show(picture, shownEmote != null);
                SidePanel.Show(text, shownEmote == null);
                if (from == null) return;
                sender.text = (mine ? "You" : from.Name) + group;
                avatar.Avatar = from.Avatar;
                avatar.Seat = from.Seat;
            }
        }

        /// <summary>One person in the voice list.</summary>
        private sealed class PersonRow : VisualElement
        {
            private readonly AvatarView avatar = new AvatarView();
            private readonly Label personName = new Label();
            private readonly Label state = new Label();
            private readonly Button mute;
            private readonly Slider volume = new Slider(0f, 1f);
            private readonly VisualElement muteIcon = new VisualElement();
            private DraftPlayer player;

            public PersonRow(System.Action<DraftPlayer> onMute, System.Action<DraftPlayer, float> onVolume)
            {
                AddToClassList("row");
                AddToClassList("person");
                var words = new VisualElement();
                words.AddToClassList("grow");
                personName.AddToClassList("person__name");
                personName.enableRichText = false;
                state.AddToClassList("caption");
                words.Add(personName);
                words.Add(state);
                volume.AddToClassList("slider");
                volume.tooltip = "How loud you hear them";
                volume.RegisterValueChangedCallback(change => onVolume(player, change.newValue));
                words.Add(volume);
                mute = new Button(() => onMute(player));
                mute.RemoveFromClassList(Button.ussClassName);
                mute.AddToClassList("icon-button");
                muteIcon.AddToClassList("icon");
                mute.Add(muteIcon);
                Add(avatar);
                Add(words);
                Add(mute);
            }

            public void Show(DraftPlayer who)
            {
                player = who;
                avatar.Avatar = who.Avatar;
                avatar.Seat = who.Seat;
                personName.text = who.IsYou ? who.Name + " (you)" : who.Name;
                state.text = !who.InVoice ? "Not in voice" : who.IsMuted ? "Muted" : who.IsMutedForMe ? "Muted for you" : "In voice";
                EnableInClassList("person--out", !who.InVoice);
                mute.style.display = who.IsYou || !who.InVoice ? DisplayStyle.None : DisplayStyle.Flex;
                SidePanel.Show(volume, !who.IsYou && who.InVoice && !who.IsMutedForMe);
                volume.SetValueWithoutNotify(who.Volume);
                mute.tooltip = who.IsMutedForMe ? "Hear them again" : "Mute for me";
                muteIcon.EnableInClassList("icon-speaker-slash", who.IsMutedForMe);
                muteIcon.EnableInClassList("icon-speaker-high", !who.IsMutedForMe);
                RefreshSpeaking();
            }

            public void RefreshSpeaking() => avatar.Speaking = player != null && player.IsSpeaking && !player.IsMutedForMe;
        }
    }
}

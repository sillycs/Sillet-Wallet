using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Sillet.App.Services;

namespace Sillet.App.ViewModels
{
    public sealed class TutorialStep
    {
        public TutorialStep(string text, string page, string anchor, string pose)
        {
            Text = text;
            Page = page;
            Anchor = anchor;
            Pose = pose;
        }

        public string Text { get; }
        public string Page { get; }
        public string Anchor { get; }
        public string Pose { get; }
    }

    public sealed class TutorialViewModel : ObservableObject
    {
        public static bool Supported { get; set; }
        public static bool Compact { get; set; }

        private static readonly Random Dice = new Random();

        private static readonly TutorialStep[] Script =
        {
            new TutorialStep("Hi! I'm Blob, the little guy of Sillet. Let me show you around, it only takes a minute", "home", "center", "talk"),
            new TutorialStep("You can click on me whenever you want and I will disappear, no hard feelings", null, "center", "cap"),
            new TutorialStep("This is Home. Your total balance is at the top, and below it your coins with their prices and how they moved", "home", "page", "explain"),
            new TutorialStep("On the left is the menu. It takes you to every page, and the button at the top collapses it. You can also press Ctrl and B", null, "nav", "explain"),
            new TutorialStep("Here you switch between your wallets, create or import a new one, or add a Ledger or a Trezor as a hardware wallet", null, "profile", "explain"),
            new TutorialStep("Market shows live prices, so you can follow the coins you care about", "market", "page", "explain"),
            new TutorialStep("Send is for paying someone. Paste or scan the address, choose the amount and check the fee before you confirm. Sillet warns you if an address looks wrong", "send", "page", "explain"),
            new TutorialStep("Receive gives you your address and a QR code for each network. Share it to get paid, and Sillet tells you the moment money arrives", "receive", "page", "explain"),
            new TutorialStep("Trade swaps one coin for another without leaving Sillet. You see the rate and the 0.5% Sillet fee before you confirm", "trade", "page", "explain"),
            new TutorialStep("Activity keeps the list of everything you sent and received, with its status, and you can save a receipt", "activity", "page", "explain"),
            new TutorialStep("The bell tells you about payments, news and big price moves", null, "bell", "explain"),
            new TutorialStep("Connect links Sillet to apps and websites that ask to use your wallet, and Plugins adds extra pages and shortcuts. Nothing moves without your approval", null, "navBottom", "explain"),
            new TutorialStep("Settings is where you protect your wallet: password, security checkup, backup, language, themes and more", "settings", "page", "shield"),
            new TutorialStep("Write your recovery phrase on paper and keep it offline. It is the only way to get your money back, and nobody can recover it for you", null, "page", "shield"),
            new TutorialStep("If you like Sillet, you can support the Raton team from Donate", null, "navBottom", "love"),
            new TutorialStep("That is everything! Enjoy Sillet. I will be around, bye bye!", "home", "center", "happy"),
        };

        private static readonly TutorialStep[] PhoneScript =
        {
            new TutorialStep("Hi! I'm Blob, the little guy of Sillet. Let me show you around, it only takes a minute", "home", "center", "talk"),
            new TutorialStep("You can click on me whenever you want and I will disappear, no hard feelings", null, "center", "cap"),
            new TutorialStep("This is Home. Your total balance is at the top, and below it your coins with their prices and how they moved", "home", "page", "explain"),
            new TutorialStep("Tap your wallet name up here to switch wallets, create or import a new one, or add a Ledger as a hardware wallet", null, "profile", "explain"),
            new TutorialStep("The bottom bar jumps between Home, Market, Activity and Settings, and the round plus button opens quick actions like Send, Receive, Donate, Connect and Plugins", null, "navBottom", "explain"),
            new TutorialStep("Market shows live prices, so you can follow the coins you care about", "market", "page", "explain"),
            new TutorialStep("Send is for paying someone. Paste or scan the address, choose the amount and check the fee before you confirm. Sillet warns you if an address looks wrong", "send", "page", "explain"),
            new TutorialStep("Receive gives you your address and a QR code for each network. Share it to get paid, and Sillet tells you the moment money arrives", "receive", "page", "explain"),
            new TutorialStep("Activity keeps the list of everything you sent and received, with its status, and you can save a receipt", "activity", "page", "explain"),
            new TutorialStep("The bell tells you about payments, news and big price moves", null, "bell", "explain"),
            new TutorialStep("Settings is where you protect your wallet: password, security checkup, backup, language and more", "settings", "page", "shield"),
            new TutorialStep("Also in Settings you can pick a theme, use your own picture as the background and add Plugins from the quick actions", null, "page", "explain"),
            new TutorialStep("Write your recovery phrase on paper and keep it offline. It is the only way to get your money back, and nobody can recover it for you", null, "page", "shield"),
            new TutorialStep("If you like Sillet, you can support the Raton team from Donate", null, "navBottom", "love"),
            new TutorialStep("That is everything! Enjoy Sillet. I will be around, bye bye!", "home", "center", "happy"),
        };

        private static TutorialStep[] Steps
        {
            get { return Compact ? PhoneScript : Script; }
        }

        private readonly MainViewModel main;
        private CancellationTokenSource cancel;
        private TaskCompletionSource<bool> advance;
        private bool typing;
        private bool finishTyping;
        private bool isOffer;
        private bool isPlaying;
        private string subtitle = "";
        private string fullText = "";
        private string pose = "idle";
        private string anchor = "center";
        private int lastSound = -1;

        public TutorialViewModel(MainViewModel main)
        {
            this.main = main;
            StartCommand = new RelayCommand(Begin);
            SkipCommand = new RelayCommand(Decline);
            NextCommand = new RelayCommand(Next);
            CloseCommand = new RelayCommand(Vanish);
        }

        public RelayCommand StartCommand { get; }
        public RelayCommand SkipCommand { get; }
        public RelayCommand NextCommand { get; }
        public RelayCommand CloseCommand { get; }

        public bool IsOffer
        {
            get { return isOffer; }
            private set
            {
                if (Set(ref isOffer, value)) Raise(nameof(IsActive));
            }
        }

        public bool IsPlaying
        {
            get { return isPlaying; }
            private set
            {
                if (Set(ref isPlaying, value)) Raise(nameof(IsActive));
            }
        }

        public bool IsActive
        {
            get { return isOffer || isPlaying; }
        }

        public string Subtitle
        {
            get { return subtitle; }
            private set
            {
                if (Set(ref subtitle, value)) Raise(nameof(SubtitleRest));
            }
        }

        public string SubtitleRest
        {
            get
            {
                if (fullText.Length <= subtitle.Length) return "";
                return fullText.Substring(subtitle.Length);
            }
        }

        public string Pose
        {
            get { return pose; }
            private set { Set(ref pose, value); }
        }

        public string Anchor
        {
            get { return anchor; }
            private set { Set(ref anchor, value); }
        }

        public async void OfferSoon()
        {
            if (!Supported || main.Settings.TutorialSeen || IsActive) return;
            await Task.Delay(1100);
            if (!main.IsUnlocked || IsActive || main.Settings.TutorialSeen) return;
            IsOffer = true;
        }

        public void Replay()
        {
            if (!Supported || IsActive || !main.IsUnlocked) return;
            Begin();
        }

        public void Stop()
        {
            var source = cancel;
            cancel = null;
            if (source != null) source.Cancel();
            IsOffer = false;
            IsPlaying = false;
            fullText = "";
            Subtitle = "";
            Pose = "idle";
        }

        private void Decline()
        {
            MarkSeen();
            IsOffer = false;
        }

        private void MarkSeen()
        {
            if (main.Settings.TutorialSeen) return;
            main.Settings.TutorialSeen = true;
            main.Settings.Save();
        }

        private async void Begin()
        {
            MarkSeen();
            IsOffer = false;
            var source = new CancellationTokenSource();
            cancel = source;
            Subtitle = "";
            Anchor = "center";
            Pose = "appear";
            IsPlaying = true;
            try
            {
                await Task.Delay(900, source.Token);
                foreach (var step in Steps)
                {
                    if (step.Page != null) main.Navigate(step.Page);
                    if (Anchor != step.Anchor)
                    {
                        Anchor = step.Anchor;
                        await Task.Delay(1000, source.Token);
                    }
                    Pose = step.Pose;
                    await Task.Delay(150, source.Token);
                    await TypeAsync(Loc.T(step.Text), source.Token);
                    await HoldAsync(Loc.T(step.Text).Length, source.Token);
                }
                Vanish();
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task TypeAsync(string text, CancellationToken token)
        {
            typing = true;
            finishTyping = false;
            fullText = text;
            Subtitle = "";
            Raise(nameof(SubtitleRest));
            try
            {
                for (int index = 0; index < text.Length; index++)
                {
                    token.ThrowIfCancellationRequested();
                    if (finishTyping)
                    {
                        Subtitle = text;
                        break;
                    }
                    Subtitle = text.Substring(0, index + 1);
                    if (char.IsLetterOrDigit(text[index])) PlayTalk();
                    await Task.Delay(text[index] == ',' || text[index] == '.' || text[index] == '!' ? 300 : 62, token);
                }
            }
            finally
            {
                typing = false;
            }
        }

        private async Task HoldAsync(int length, CancellationToken token)
        {
            var source = new TaskCompletionSource<bool>();
            advance = source;
            var wait = Task.Delay(Math.Max(1800, length * 38), token);
            await Task.WhenAny(source.Task, wait);
            advance = null;
            token.ThrowIfCancellationRequested();
        }

        private void PlayTalk()
        {
            int pick;
            do
            {
                pick = Dice.Next(Sounds.TalkSounds.Length);
            }
            while (pick == lastSound);
            lastSound = pick;
            Sounds.PlayFree(Sounds.TalkSounds[pick]);
        }

        private void Next()
        {
            if (!IsPlaying) return;
            if (typing)
            {
                finishTyping = true;
                return;
            }
            var waiting = advance;
            if (waiting != null) waiting.TrySetResult(true);
        }

        private void Vanish()
        {
            if (!IsPlaying || Pose == "vanish") return;
            var source = cancel;
            if (source != null) source.Cancel();
            fullText = "";
            Subtitle = "";
            Pose = "vanish";
        }

        public void Finish()
        {
            cancel = null;
            IsPlaying = false;
            fullText = "";
            Subtitle = "";
            Pose = "idle";
            if (main.IsUnlocked) main.Navigate("home");
        }
    }
}

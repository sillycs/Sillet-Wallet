// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System.Windows;
using Sillet.App.Services;

namespace Sillet.App.Views
{
    public partial class InstallWindow : Window
    {
        public InstallWindow() : this(false, false)
        {
        }

        public InstallWindow(bool hasWallet, bool alreadyInstalled)
        {
            InitializeComponent();
            TitleText.Text = hasWallet ? Loc.T("Wanna run the installer?") : Loc.T("Install Sillet");
            BodyText.Text = Loc.T("Pick what you want. Your wallet stays exactly where it is");
            if (alreadyInstalled)
            {
                MoveRow.Visibility = Visibility.Collapsed;
                MoveBox.IsChecked = false;
            }
        }

        public bool Accepted { get; private set; }
        public bool MoveToUserFolder { get { return MoveBox.IsChecked == true; } }
        public bool DesktopShortcut { get { return DesktopBox.IsChecked == true; } }
        public bool StartMenuShortcut { get { return StartBox.IsChecked == true; } }

        private void OnInstall(object sender, RoutedEventArgs e)
        {
            Accepted = true;
            Close();
        }

        private void OnSkip(object sender, RoutedEventArgs e)
        {
            Accepted = false;
            Close();
        }
    }
}

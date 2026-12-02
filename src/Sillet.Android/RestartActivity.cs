// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using Android.App;
using Android.Content;
using Android.OS;

namespace Sillet.Droid
{
    [Activity(Theme = "@android:style/Theme.Translucent.NoTitleBar", Process = ":restart", Exported = false, ExcludeFromRecents = true, NoHistory = true)]
    public class RestartActivity : Activity
    {
        public const string OldProcessExtra = "oldProcess";

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            var oldProcess = Intent == null ? 0 : Intent.GetIntExtra(OldProcessExtra, 0);
            if (oldProcess > 0 && oldProcess != Android.OS.Process.MyPid()) Android.OS.Process.KillProcess(oldProcess);
            try
            {
                var launch = PackageManager.GetLaunchIntentForPackage(PackageName);
                if (launch != null)
                {
                    launch.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTask);
                    StartActivity(launch);
                }
            }
            catch (Java.Lang.Exception)
            {
            }
            Finish();
            Java.Lang.Runtime.GetRuntime().Exit(0);
        }
    }
}

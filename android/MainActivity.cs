using System;
using System.IO;
using System.Runtime.InteropServices;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;

namespace LastBell;

/// <summary>
/// Android entry point. Extends NativeActivity, which loads libraylib.so and runs
/// raylib's android_main on its own thread. The .NET runtime is already running by
/// then (MonoRuntimeProvider starts before any activity), so OnCreate only has to:
///   1. point GamePaths at the app's files dir,
///   2. unpack the APK assets there (the game reads files from disk),
///   3. hand the managed game entry to the native shim, which runs it on the
///      android_main thread - the thread raylib requires InitWindow to be called from.
/// </summary>
[Activity(Label = "Last Bell", MainLauncher = true,
    ScreenOrientation = ScreenOrientation.Landscape,
    Theme = "@android:style/Theme.NoTitleBar.Fullscreen",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize)]
[MetaData("android.app.lib_name", Value = "raylib")]
public class MainActivity : NativeActivity
{
    [DllImport("raylib", CallingConvention = CallingConvention.Cdecl)]
    private static extern void raylib_android_set_game_main(IntPtr fn);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GameMainFn();

    private static GameMainFn _keepAlive;   // root the delegate so the GC never collects it

    protected override void OnCreate(Bundle savedInstanceState)
    {
        GamePaths.Root = FilesDir.AbsolutePath;   // == raylib's internalDataPath
        _keepAlive = RunGame;
        raylib_android_set_game_main(Marshal.GetFunctionPointerForDelegate(_keepAlive));

        base.OnCreate(savedInstanceState);         // loads libraylib.so, starts android_main
        Window.AddFlags(WindowManagerFlags.KeepScreenOn);
    }

    /// <summary>Runs on the android_main thread, called by the native shim.</summary>
    private static void RunGame()
    {
        UnpackAssets();
        Program.Main(Array.Empty<string>());
        // after Program.Main returns, the native shim returns too and the activity finishes
    }

    // ---------------------------------------------------------------- first-launch asset unpack
    private const string UnpackStamp = "v1.0.1";   // bump when assets change

    private static void UnpackAssets()
    {
        try
        {
            var ctx = Application.Context;
            string dst = Path.Combine(GamePaths.Root, "assets");
            string stamp = Path.Combine(dst, ".unpacked");
            if (File.Exists(stamp) && File.ReadAllText(stamp) == UnpackStamp) return;

            Console.WriteLine("LastBell: unpacking game assets to " + dst);
            CopyTree(ctx, "assets", dst);
            Directory.CreateDirectory(dst);
            File.WriteAllText(stamp, UnpackStamp);
            Console.WriteLine("LastBell: asset unpack done");
        }
        catch (Exception e)
        {
            Console.WriteLine("LastBell: asset unpack failed: " + e);
        }
    }

    private static void CopyTree(Context ctx, string src, string dst)
    {
        Directory.CreateDirectory(dst);
        string[] entries = ctx.Assets.List(src);
        if (entries == null) return;
        foreach (string name in entries)
        {
            string rel = src + "/" + name;
            if (name.EndsWith("/"))
            {
                CopyTree(ctx, rel, Path.Combine(dst, name.TrimEnd('/')));
            }
            else
            {
                string[] sub = ctx.Assets.List(rel);   // directories list back non-empty
                if (sub != null && sub.Length > 0 && !HasExtension(name))
                {
                    CopyTree(ctx, rel, Path.Combine(dst, name));
                }
                else
                {
                    using var s = ctx.Assets.Open(rel);
                    using var o = File.Create(Path.Combine(dst, name));
                    s.CopyTo(o);
                }
            }
        }
    }

    private static bool HasExtension(string name) => name.Contains('.');
}

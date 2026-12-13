using System.Runtime.InteropServices;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.MacOS;

/// <summary>
/// Schaltet die Aktivierungsrichtlinie von <c>NSApplication</c> (nach MCACC): Regular hat ein Dock-Symbol und ein
/// App-Menü, Accessory keins von beiden, das Symbol in der Menüleiste bleibt. Avalonia setzt die Richtlinie nur beim
/// Start, daher geht es hier über die Objective-C-Laufzeit. Nur auf dem Hauptthread aufrufen.
/// </summary>
public sealed partial class MacDockIcon : IDockIcon
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const nint Regular = 0;
    private const nint Accessory = 1;

    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
        var app = SendIntPtr(GetClass("NSApplication"), RegisterName("sharedApplication"));
        if (app == 0)
        {
            return;
        }

        SendBool(app, RegisterName("setActivationPolicy:"), visible ? Regular : Accessory);
        if (visible)
        {
            // Eine App, die Accessory war, kommt als Regular nicht von selbst nach vorn.
            SendVoid(app, RegisterName("activateIgnoringOtherApps:"), activate: true);
        }
    }

    [LibraryImport(ObjC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint GetClass(string name);

    [LibraryImport(ObjC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RegisterName(string name);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendIntPtr(nint receiver, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool SendBool(nint receiver, nint selector, nint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void SendVoid(nint receiver, nint selector, [MarshalAs(UnmanagedType.U1)] bool activate);
}

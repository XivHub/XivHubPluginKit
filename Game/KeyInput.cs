using System;
using System.Runtime.InteropServices;

namespace XivHubPluginKit.Game;

/// <summary>How <see cref="KeyInput"/> delivers a key to the game window.</summary>
public enum KeyInputMethod
{
    /// <summary><c>WM_KEYDOWN</c>, <c>WM_CHAR</c>, <c>WM_KEYUP</c> through <c>SendMessage</c>: what a
    /// physical key produces once the message loop's <c>TranslateMessage</c> has run, delivered
    /// synchronously. The character travels in <c>WM_CHAR</c>, so the keyboard layout does not matter.</summary>
    SendDownCharUp,
    /// <summary>The same three messages through <c>PostMessage</c>, handled on the next message pump.</summary>
    PostDownCharUp,
    /// <summary><c>WM_KEYDOWN</c> and <c>WM_KEYUP</c> through <c>PostMessage</c>, leaving the game's own
    /// <c>TranslateMessage</c> to make the <c>WM_CHAR</c>. Uses the virtual key of the current layout,
    /// so a character that needs Shift arrives unshifted.</summary>
    PostDownUp,
    /// <summary><c>WM_CHAR</c> alone through <c>SendMessage</c>; a text input that reads only characters
    /// accepts it, one that reacts to key-down does not.</summary>
    SendCharOnly,
}

/// <summary>
/// Sends keystrokes to the game's own window as window messages, the way a keyboard would, so a
/// focused native text input (a chat line, a minigame's input bar) receives typed text. Windows
/// only; BCL and user32, no Dalamud services.
/// </summary>
public static class KeyInput
{
    public const ushort VkBack = 0x08;
    public const ushort VkReturn = 0x0D;
    public const ushort VkEscape = 0x1B;

    private const uint WmKeyDown = 0x0100;
    private const uint WmKeyUp = 0x0101;
    private const uint WmChar = 0x0102;
    private const uint MapvkVkToVsc = 0;

    private static nint window;

    /// <summary>Types one character. False when the game window was not found.</summary>
    public static bool Char(char c, KeyInputMethod method)
    {
        var scan = VkKeyScanW(c);
        // VkKeyScan answers -1 in both bytes for a character the layout has no key for; WM_CHAR
        // still carries it, so only the key-down/up pair is left without a virtual key.
        var vk = scan == -1 ? (ushort)0 : (ushort)(scan & 0xFF);
        return Send(vk, c, method);
    }

    /// <summary>Presses a virtual key that also produces a control character, such as
    /// <see cref="VkBack"/> (0x08) or <see cref="VkReturn"/> (0x0D), whose <c>WM_CHAR</c> is the
    /// same value.</summary>
    public static bool Key(ushort vk, KeyInputMethod method) => Send(vk, (char)vk, method);

    private static bool Send(ushort vk, char c, KeyInputMethod method)
    {
        var hwnd = GameWindow();
        if (hwnd == 0) return false;

        // lParam per the WM_KEYDOWN/WM_KEYUP documentation: repeat count 1 in bits 0-15, the scan
        // code in 16-23; key-up adds the previous-state (30) and transition (31) bits.
        var scanCode = vk == 0 ? 0u : MapVirtualKeyW(vk, MapvkVkToVsc);
        var down = (nint)(1 | (scanCode << 16));
        var up = (nint)unchecked((int)(1 | (scanCode << 16) | (1u << 30) | (1u << 31)));

        switch (method)
        {
            case KeyInputMethod.SendDownCharUp:
                if (vk != 0) SendMessageW(hwnd, WmKeyDown, vk, down);
                SendMessageW(hwnd, WmChar, c, down);
                if (vk != 0) SendMessageW(hwnd, WmKeyUp, vk, up);
                return true;
            case KeyInputMethod.PostDownCharUp:
                if (vk != 0) PostMessageW(hwnd, WmKeyDown, vk, down);
                PostMessageW(hwnd, WmChar, c, down);
                if (vk != 0) PostMessageW(hwnd, WmKeyUp, vk, up);
                return true;
            case KeyInputMethod.PostDownUp:
                if (vk == 0) return false;
                PostMessageW(hwnd, WmKeyDown, vk, down);
                PostMessageW(hwnd, WmKeyUp, vk, up);
                return true;
            case KeyInputMethod.SendCharOnly:
                SendMessageW(hwnd, WmChar, c, down);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Whether the game window is the foreground window, the one receiving the user's keys.</summary>
    public static bool GameFocused()
    {
        var hwnd = GameWindow();
        return hwnd != 0 && GetForegroundWindow() == hwnd;
    }

    /// <summary>The top-level <c>FFXIVGAME</c> window owned by this process, cached once found.</summary>
    public static nint GameWindow()
    {
        if (window != 0 && IsWindow(window)) return window;
        window = 0;
        var pid = (uint)Environment.ProcessId;
        nint h = 0;
        while ((h = FindWindowExW(0, h, "FFXIVGAME", null)) != 0)
        {
            GetWindowThreadProcessId(h, out var owner);
            if (owner == pid) return window = h;
        }
        return 0;
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern short VkKeyScanW(char ch);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowExW(nint parent, nint childAfter, string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hWnd);
}

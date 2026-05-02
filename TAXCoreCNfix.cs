using BepInEx;
using BepInEx.Hacknet;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Hacknet.Extensions;
using HarmonyLib;
using Hacknet;
using Hacknet.Gui;
using Microsoft.Xna.Framework.Input;

namespace TAXCoreCNfix;

[BepInPlugin(ModGUID, ModName, ModVer)]
public class TAXCoreCNfix : HacknetPlugin
{
    public const string ModGUID = "TX.Cnfix.Dsl";
    public const string ModName = "TAXCoreCNfix";
    public const string ModVer = "1.0.0";
    string Txet = @"[TAXCoreCNfix]: Chinese Input Fix Load Successful";
    public override bool Load()
    {
        Color startColor = new Color(0, 255, 119);
        Color endColor = new Color(255, 98, 219);
        GradientAsciiPrinter.PrintGradientAscii(Txet, startColor, endColor);

        ChineseIME.Initialize();

        var harmony = new Harmony(ModGUID);
        harmony.PatchAll();

        return true;
    }

    [HarmonyPatch(typeof(Terminal), "Update")]
    public static class TerminalUpdatePatch
    {
        public static void Postfix(Terminal __instance, float t)
        {
            if (__instance.os.inputEnabled && !__instance.inputLocked)
            {
                ChineseIME.Update(GuiData.getKeyboadState(), GuiData.getLastKeyboadState(), __instance);
            }
        }
    }

    [HarmonyPatch(typeof(Terminal), "Draw")]
    public static class TerminalDrawPatch
    {
        public static void Postfix(Terminal __instance, float t)
        {
            ChineseIME.Draw(GuiData.spriteBatch, __instance);
        }
    }

    [HarmonyPatch(typeof(GuiData), "getFilteredKeys")]
    public static class GuiDataGetFilteredKeysPatch
    {
        public static bool Prefix(ref char[] __result)
        {
            if (ChineseIME.IsActive)
            {
                
                GuiData.TextInputHook.clearBuffer();
                __result = new char[0];
                return false; 
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TextBox), "getFilteredStringInput")]
    public static class TextBoxGetFilteredStringInputPatch
    {
        public static bool Prefix(string s, KeyboardState input, KeyboardState lastInput, ref string __result)
        {
            if (ChineseIME.IsActive)
            {
                
                
                
                
                Keys[] pressedKeys = input.GetPressedKeys();
                for (int i = 0; i < pressedKeys.Length; i++)
                {
                    if (!lastInput.IsKeyDown(pressedKeys[i]))
                    {
                        Keys key = pressedKeys[i];
                        if (key == Keys.Tab) TextBox.TabWasPresed = true;
                        else if (key == Keys.Up) TextBox.UpWasPresed = true;
                        else if (key == Keys.Down) TextBox.DownWasPresed = true;
                        else if (key == Keys.Left) TextBox.cursorPosition = Math.Max(0, TextBox.cursorPosition - 1);
                        else if (key == Keys.Right) TextBox.cursorPosition = Math.Min(s.Length, TextBox.cursorPosition + 1);
                        else if (key == Keys.Home) TextBox.cursorPosition = 0;
                        else if (key == Keys.End) TextBox.cursorPosition = s.Length;
                        else if (key == Keys.Delete)
                        {
                            if (s.Length > 0 && TextBox.cursorPosition < s.Length)
                            {
                                s = s.Remove(TextBox.cursorPosition, 1);
                            }
                        }
                    }
                }
                __result = s;
                return false; 
            }
            return true;
        }
    }
    [HarmonyPatch(typeof(OS), "quitGame")]
    public static class OSQuitGamePatch
    {
        public static void Prefix()
        {
            ChineseIME.IsActive = false;
        }
    }

    [HarmonyPatch(typeof(GameScreen), "ExitScreen")]
    public static class GameScreenExitScreenPatch
    {
        public static void Prefix(GameScreen __instance)
        {
            if (__instance is OS)
            {
                ChineseIME.IsActive = false;
            }
        }
    }

    
    public struct Color
    {
        public byte R;
        public byte G;
        public byte B;

        public Color(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }
    }

    public class GradientAsciiPrinter
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
        private static bool EnableAnsiColors()
        {
            try
            {
                
                IntPtr stdHandle = GetStdHandle(-11);
                if (stdHandle == IntPtr.Zero || stdHandle.ToInt32() == -1)
                {
                    return false;
                }

                if (!GetConsoleMode(stdHandle, out var lpMode))
                {
                    return false;
                }

                
                const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;
                uint dwMode = lpMode | ENABLE_VIRTUAL_TERMINAL_PROCESSING;
                return SetConsoleMode(stdHandle, dwMode);
            }
            catch
            {
                return false;
            }
        }

        
        
        
        
        
        
        
        private static Color InterpolateColor(Color start, Color end, float t)
        {
            
            t = Math.Max(0.0f, Math.Min(1.0f, t));

            byte r = (byte)(start.R + (end.R - start.R) * t);
            byte g = (byte)(start.G + (end.G - start.G) * t);
            byte b = (byte)(start.B + (end.B - start.B) * t);

            return new Color(r, g, b);
        }

        
        
        
        
        
        
        public static void PrintGradientAscii(string art, Color startColor, Color endColor)
        {
            Console.OutputEncoding = Encoding.UTF8;
            bool ansiSupported = EnableAnsiColors();

            string[] lines = art.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);

            
            int maxLength = 0;
            foreach (string line in lines)
            {
                if (line.Length > maxLength)
                {
                    maxLength = line.Length;
                }
            }

            
            foreach (string line in lines)
            {
                for (int i = 0; i < line.Length; i++)
                {
                    
                    float t = (maxLength <= 1) ? 0.0f : (float)i / (maxLength - 1);

                    
                    Color currentColor = InterpolateColor(startColor, endColor, t);

                    if (ansiSupported)
                    {
                        
                        Console.Write($"\u001b[38;2;{currentColor.R};{currentColor.G};{currentColor.B}m{line[i]}");
                    }
                    else
                    {
                        
                        
                        ConsoleColor consoleColor = MapToConsoleColor(currentColor);
                        Console.ForegroundColor = consoleColor;
                        Console.Write(line[i]);
                    }
                }

                
                if (ansiSupported)
                {
                    Console.Write("\u001b[0m"); 
                }
                Console.ResetColor(); 
                Console.WriteLine();
            }
        }

        
        
        
        
        
        private static ConsoleColor MapToConsoleColor(Color color)
        {
            
            int grayScale = (int)(0.299 * color.R + 0.587 * color.G + 0.114 * color.B);

            
            
            if (grayScale > 128)
            {
                
                if (color.R > color.G && color.R > color.B)
                    return ConsoleColor.Red;
                else if (color.G > color.R && color.G > color.B)
                    return ConsoleColor.Green;
                else if (color.B > color.R && color.B > color.G)
                    return ConsoleColor.Blue;
                else
                    return ConsoleColor.White;
            }
            else
            {
                
                if (color.R > color.G && color.R > color.B)
                    return ConsoleColor.DarkRed;
                else if (color.G > color.R && color.G > color.B)
                    return ConsoleColor.DarkGreen;
                else if (color.B > color.R && color.B > color.G)
                    return ConsoleColor.DarkBlue;
                else
                    return ConsoleColor.Black;
            }
        }
    }
}

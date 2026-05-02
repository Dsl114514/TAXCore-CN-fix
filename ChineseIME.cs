using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Hacknet;
using Hacknet.Gui;

namespace TAXCoreCNfix
{
    public static class ChineseIME
    {
        public static bool IsActive = false;
        public static string PinyinBuffer = "";
        public static List<string> Candidates = new List<string>();
        public static List<string> AllMatchingCandidates = new List<string>();
        public static Dictionary<string, List<string>> PinyinDictionary = new Dictionary<string, List<string>>();
        
        private static int pageIndex = 0;
        private static int pageSize = 9;
        private static string resourceName = "TAXCoreCNfix.CNfix.txt";
        private static string currentMatchedSyllable = "";
        private static int lastUpdateFrameId = -1;

        public static void Initialize()
        {
            var assembly = typeof(ChineseIME).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    string localPath = Path.Combine(Path.GetDirectoryName(assembly.Location), "CNfix.txt");
                    if (File.Exists(localPath)) LoadFromFile(localPath);
                    return;
                }

                using (StreamReader reader = new StreamReader(stream))
                {
                    string content = reader.ReadToEnd();
                    string[] lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                    ParseLines(lines);
                }
            }
        }

        private static void LoadFromFile(string path)
        {
            string[] lines = File.ReadAllLines(path);
            ParseLines(lines);
        }

        private static void ParseLines(string[] lines)
        {
            foreach (var line in lines)
            {
                var parts = line.Split(',');
                if (parts.Length >= 2)
                {
                    string character = parts[0];
                    string pinyin = parts[1].ToLower();
                    
                    if (!PinyinDictionary.ContainsKey(pinyin))
                    {
                        PinyinDictionary[pinyin] = new List<string>();
                    }
                    if (!PinyinDictionary[pinyin].Contains(character))
                    {
                        PinyinDictionary[pinyin].Add(character);
                    }
                }
            }
        }

        public static void Update(KeyboardState state, KeyboardState lastState, Terminal terminal)
        {
            
            int currentFrameId = TextBox.FramesSelected;
            if (lastUpdateFrameId == currentFrameId) return;
            lastUpdateFrameId = currentFrameId;

            if ((state.IsKeyDown(Keys.LeftShift) && !lastState.IsKeyDown(Keys.LeftShift)) ||
                (state.IsKeyDown(Keys.RightShift) && !lastState.IsKeyDown(Keys.RightShift)))
            {
                IsActive = !IsActive;
                ResetBuffer();
                return; 
            }

            if (!IsActive) return;

            
            if (terminal.os != null && (terminal.os.HasExitedAndEnded))
            { 
                IsActive = false;
                ResetBuffer();
                return;
            }

            Keys[] pressedKeys = state.GetPressedKeys();
            foreach (var key in pressedKeys)
            {
                if (!lastState.IsKeyDown(key))
                {
                    if (key >= Keys.A && key <= Keys.Z)
                    {
                        PinyinBuffer += key.ToString().ToLower();
                        UpdateCandidates();
                    }
                    else if (key == Keys.OemQuotes) 
                    {
                        PinyinBuffer += "'";
                        UpdateCandidates();
                    }
                    else if (key == Keys.Back)
                    {
                        if (PinyinBuffer.Length > 0)
                        {
                            PinyinBuffer = PinyinBuffer.Substring(0, PinyinBuffer.Length - 1);
                            UpdateCandidates();
                        }
                        else
                        {
                            DeleteFromTerminal(terminal);
                        }
                    }
                    else if (key >= Keys.D1 && key <= Keys.D9)
                    {
                        int num = key - Keys.D1;
                        if (num < Candidates.Count)
                        {
                            InsertCharacter(Candidates[num], terminal);
                        }
                    }
                    else if (key == Keys.Space)
                    {
                        if (Candidates.Count > 0)
                        {
                            InsertCharacter(Candidates[0], terminal);
                        }
                        else if (PinyinBuffer.Length > 0)
                        {
                            ResetBuffer();
                        }
                    }
                    else if (key == Keys.OemCloseBrackets) 
                    {
                        if ((pageIndex + 1) * pageSize < AllMatchingCandidates.Count)
                        {
                            pageIndex++;
                            UpdateDisplayPage();
                        }
                    }
                    else if (key == Keys.OemOpenBrackets) 
                    {
                        if (pageIndex > 0)
                        {
                            pageIndex--;
                            UpdateDisplayPage();
                        }
                    }
                    else if (key == Keys.Escape)
                    {
                        IsActive = false;
                        ResetBuffer();
                    }
                }
            }
        }

        private static void ResetBuffer()
        {
            PinyinBuffer = "";
            AllMatchingCandidates.Clear();
            Candidates.Clear();
            pageIndex = 0;
            currentMatchedSyllable = "";
            
            
            
            if (GuiData.TextInputHook != null)
            {
                GuiData.TextInputHook.clearBuffer();
            }
        }

        private static void UpdateCandidates()
        {
            AllMatchingCandidates.Clear();
            pageIndex = 0;
            currentMatchedSyllable = "";

            if (string.IsNullOrEmpty(PinyinBuffer))
            {
                Candidates.Clear();
                return;
            }

            
            string firstPart = PinyinBuffer;
            int quoteIndex = PinyinBuffer.IndexOf('\'');
            if (quoteIndex > 0)
            {
                firstPart = PinyinBuffer.Substring(0, quoteIndex);
            }
            else if (quoteIndex == 0)
            {
                
                PinyinBuffer = PinyinBuffer.Substring(1);
                UpdateCandidates();
                return;
            }

            
            bool found = false;
            
            if (quoteIndex > 0)
            {
                if (PinyinDictionary.TryGetValue(firstPart, out var list))
                {
                    AllMatchingCandidates = new List<string>(list);
                    currentMatchedSyllable = firstPart;
                    found = true;
                }
            }
            
            
            if (!found)
            {
                string pinyinOnly = firstPart.Replace("'", "");
                for (int len = Math.Min(pinyinOnly.Length, 6); len >= 1; len--)
                {
                    string sub = pinyinOnly.Substring(0, len);
                    if (PinyinDictionary.TryGetValue(sub, out var list))
                    {
                        AllMatchingCandidates = new List<string>(list);
                        currentMatchedSyllable = sub;
                        found = true;
                        break;
                    }
                }
            }

            
            if (!found)
            {
                string searchPart = firstPart.Replace("'", "");
                foreach (var kv in PinyinDictionary)
                {
                    if (kv.Key.StartsWith(searchPart))
                    {
                        foreach (var c in kv.Value)
                        {
                            if (!AllMatchingCandidates.Contains(c)) AllMatchingCandidates.Add(c);
                        }
                    }
                }
            }

            UpdateDisplayPage();
        }

        private static void UpdateDisplayPage()
        {
            Candidates = AllMatchingCandidates
                .Skip(pageIndex * pageSize)
                .Take(pageSize)
                .ToList();
        }

        private static void InsertCharacter(string c, Terminal terminal)
        {
            string line = terminal.currentLine;
            int pos = Math.Max(0, Math.Min(TextBox.cursorPosition, line.Length));
            
            terminal.currentLine = line.Substring(0, pos) + c + line.Substring(pos);
            TextBox.cursorPosition += c.Length;
            
            
            if (!string.IsNullOrEmpty(currentMatchedSyllable))
            {
                if (PinyinBuffer.StartsWith(currentMatchedSyllable))
                {
                    PinyinBuffer = PinyinBuffer.Substring(currentMatchedSyllable.Length);
                }
                else if (PinyinBuffer.StartsWith("'" + currentMatchedSyllable))
                {
                    PinyinBuffer = PinyinBuffer.Substring(currentMatchedSyllable.Length + 1);
                }
                
                
                if (PinyinBuffer.StartsWith("'"))
                {
                    PinyinBuffer = PinyinBuffer.Substring(1);
                }
                
                if (PinyinBuffer.Length > 0) UpdateCandidates();
                else ResetBuffer();
            }
            else
            {
                ResetBuffer();
            }
        }

        private static void DeleteFromTerminal(Terminal terminal)
        {
            string line = terminal.currentLine;
            int pos = TextBox.cursorPosition;
            if (pos > 0 && line.Length > 0)
            {
                terminal.currentLine = line.Substring(0, pos - 1) + line.Substring(pos);
                TextBox.cursorPosition--;
            }
        }

        public static void Draw(SpriteBatch sb, Terminal terminal)
        {
            if (!IsActive) return;

            SpriteFont font = GuiData.tinyfont;
            float charHeight = GuiData.ActiveFontConfig.tinyFontCharHeight;
            
            Vector2 position = new Vector2(terminal.bounds.X + 10, terminal.bounds.Y + terminal.bounds.Height - charHeight * 4);
            
            if (string.IsNullOrEmpty(PinyinBuffer))
            {
                sb.DrawString(font, "[中文输入: 已开启]", position, Color.White);
            }
            else
            {
                string displayText = "拼音: ";
                
                
                if (!string.IsNullOrEmpty(currentMatchedSyllable))
                {
                    int matchLen = currentMatchedSyllable.Length;
                    string matched = PinyinBuffer.Substring(0, matchLen);
                    string remaining = PinyinBuffer.Substring(matchLen);
                    displayText += "[" + matched + "]" + remaining;
                }
                else
                {
                    displayText += PinyinBuffer;
                }
                
                displayText += "  候选: ";
                for (int i = 0; i < Candidates.Count; i++)
                {
                    displayText += (i + 1) + "." + Candidates[i] + " ";
                }

                if (AllMatchingCandidates.Count > pageSize)
                {
                    int totalPages = (AllMatchingCandidates.Count + pageSize - 1) / pageSize;
                    displayText += $"({pageIndex + 1}/{totalPages}) [【】翻页]";
                }

                sb.DrawString(font, displayText, position, Color.White);
            }
        }
    }
}

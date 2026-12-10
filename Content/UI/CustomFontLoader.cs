#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.UI
{
    public static class CustomFontLoader
    {
        private static DynamicSpriteFont? _diabolicalFont;
        private static bool _attemptedLoad;

        public static DynamicSpriteFont? GetDiabolicalFont()
        {
            if (_attemptedLoad)
                return _diabolicalFont;

            _attemptedLoad = true;
            Mod mod = ModContent.GetInstance<helluvia01>();
            const string texPath = "helluvia01/Content/Assets/Fonts/DiabolicalGothic";
            const string fntPath = "Content/Assets/Fonts/DiabolicalGothic.fnt";

            if (!ModContent.HasAsset(texPath))
            {
                mod.Logger.Warn($"[CustomFontLoader] Texture asset not found: {texPath}");
                return null;
            }

            if (!mod.FileExists(fntPath))
            {
                mod.Logger.Warn($"[CustomFontLoader] .fnt file not found in mod package: {fntPath}");
                return null;
            }

            Texture2D texture = ModContent.Request<Texture2D>(texPath, AssetRequestMode.ImmediateLoad).Value;
            using Stream stream = mod.GetFileStream(fntPath);
            XDocument doc = XDocument.Load(stream);

            var common = doc.Root?.Element("common");
            int lineSpacing = (int?)common?.Attribute("lineHeight") ?? 24;

            var glyphRects = new List<Rectangle>();
            var cropping = new List<Rectangle>();
            var chars = new List<char>();
            var kerning = new List<Vector3>();

            var charElements = doc.Root?.Element("chars")?.Elements("char");
            if (charElements != null)
            {
                foreach (var el in charElements)
                {
                    int id = (int?)el.Attribute("id") ?? 0;
                    if (id <= 0 || id > char.MaxValue)
                        continue;

                    int x = (int?)el.Attribute("x") ?? 0;
                    int y = (int?)el.Attribute("y") ?? 0;
                    int w = (int?)el.Attribute("width") ?? 0;
                    int h = (int?)el.Attribute("height") ?? 0;
                    int xOffset = (int?)el.Attribute("xoffset") ?? 0;
                    int yOffset = (int?)el.Attribute("yoffset") ?? 0;
                    int xAdvance = (int?)el.Attribute("xadvance") ?? w;

                    chars.Add((char)id);
                    glyphRects.Add(new Rectangle(x, y, w, h));
                    cropping.Add(new Rectangle(xOffset, yOffset, w, h));
                    kerning.Add(new Vector3(0f, w, xAdvance - w));
                }
            }

            _diabolicalFont = BuildFromBaseFont(mod, texture, glyphRects, cropping, chars, lineSpacing, kerning, '?');
            return _diabolicalFont;
        }

        private static DynamicSpriteFont? BuildFromBaseFont(
            Mod mod,
            Texture2D texture,
            List<Rectangle> glyphRects,
            List<Rectangle> cropping,
            List<char> chars,
            int lineSpacing,
            List<Vector3> kerning,
            char defaultCharacter)
        {
            DynamicSpriteFont baseFont = FontAssets.MouseText.Value;
            Type fontType = typeof(DynamicSpriteFont);
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            MethodInfo? cloneMethod = typeof(object).GetMethod("MemberwiseClone", flags);
            if (cloneMethod?.Invoke(baseFont, null) is not DynamicSpriteFont font)
                return null;

            FieldInfo? dictField = fontType.GetFields(flags).FirstOrDefault(f =>
                f.FieldType.IsGenericType
                && f.FieldType.GetGenericTypeDefinition() == typeof(Dictionary<,>)
                && f.FieldType.GetGenericArguments()[0] == typeof(char));

            if (dictField == null)
            {
                mod.Logger.Warn("[CustomFontLoader] Could not find character dictionary field on DynamicSpriteFont.");
                return null;
            }

            Type charDataType = dictField.FieldType.GetGenericArguments()[1];
            var newDict = (IDictionary?)Activator.CreateInstance(dictField.FieldType);
            if (newDict == null)
                return null;

            ConstructorInfo? charCtor = charDataType.GetConstructors(flags).FirstOrDefault(c =>
            {
                var p = c.GetParameters();
                return p.Length == 4
                    && p[0].ParameterType == typeof(Texture2D)
                    && p[1].ParameterType == typeof(Rectangle)
                    && p[2].ParameterType == typeof(Rectangle)
                    && p[3].ParameterType == typeof(Vector3);
            });

            FieldInfo[] charFields = charDataType.GetFields(flags);
            FieldInfo? texField = charFields.FirstOrDefault(f => f.FieldType == typeof(Texture2D));
            FieldInfo[] rectFields = charFields.Where(f => f.FieldType == typeof(Rectangle)).ToArray();
            FieldInfo? kernField = charFields.FirstOrDefault(f => f.FieldType == typeof(Vector3));

            for (int i = 0; i < chars.Count; i++)
            {
                object? entry;
                if (charCtor != null)
                {
                    entry = charCtor.Invoke(new object[] { texture, glyphRects[i], cropping[i], kerning[i] });
                }
                else
                {
                    entry = RuntimeHelpers.GetUninitializedObject(charDataType);
                    texField?.SetValue(entry, texture);
                    if (rectFields.Length >= 1) rectFields[0].SetValue(entry, glyphRects[i]);
                    if (rectFields.Length >= 2) rectFields[1].SetValue(entry, cropping[i]);
                    kernField?.SetValue(entry, kerning[i]);
                }

                newDict[chars[i]] = entry;
            }

            dictField.SetValue(font, newDict);

            // Записываем LineSpacing через backing-поле
            FieldInfo? lineSpacingField = fontType.GetField("_lineSpacing", flags)
                ?? fontType.GetField("<LineSpacing>k__BackingField", flags)
                ?? fontType.GetFields(flags).FirstOrDefault(f => f.FieldType == typeof(int) && Equals(f.GetValue(baseFont), baseFont.LineSpacing));
            lineSpacingField?.SetValue(font, lineSpacing);

            // Записываем readonly-поле DefaultCharacter и кэшированный глиф по умолчанию
            FieldInfo? defaultCharField = fontType.GetField("DefaultCharacter", flags)
                ?? fontType.GetField("_defaultCharacter", flags)
                ?? fontType.GetField("<DefaultCharacter>k__BackingField", flags);
            defaultCharField?.SetValue(font, defaultCharacter);

            if (newDict.Contains(defaultCharacter))
            {
                FieldInfo? defaultDataField = fontType.GetFields(flags).FirstOrDefault(f => f.FieldType == charDataType);
                defaultDataField?.SetValue(font, newDict[defaultCharacter]);
            }

            return font;
        }
    }
}
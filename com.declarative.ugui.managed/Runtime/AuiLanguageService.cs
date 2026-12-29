// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Runtime/AuiLanguageService.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using UnityEngine;

namespace Armagan.AUI.Managed
{
    /// <summary>Original AUI language table, fallback and global style-variable service.
    /// Ordinary Unity uses the current UI culture and application-local PlayerPrefs.</summary>
    public class AuiLanguageService : MonoBehaviour
    {
        public const string PD_KEY = "aui.lang";

        // Baked by AUI/Rebuild Language Table; hidden because a 3 x 200 string table is noise in
        // the inspector and editing it by hand would desync the key indices views carry.
        [HideInInspector] public string[] langCodes;
        [HideInInspector] public string[] langNames;
        /// <summary>
        /// Per language: written right to left. Its values were shaped at bake (Core AuiRtl), and
        /// views turn isRightToLeftText on for keyed labels while it is the current language.
        /// </summary>
        [HideInInspector] public bool[] langRtl;
        [HideInInspector] public int defaultLang;
        [HideInInspector] public int keyCount;
        [HideInInspector] public string[] keys;
        [HideInInspector] public string[] values;

        private AuiView[] _views = new AuiView[16];
        private int _viewCount;
        private int _lang = -1;
        private bool _userChosen;

        // ---------------------------------------------------------------- lookup

        public int GetLanguage()
        {
            EnsureInit();
            return _lang;
        }

        public string GetLanguageCode()
        {
            EnsureInit();
            return langCodes != null && _lang >= 0 && _lang < langCodes.Length ? langCodes[_lang] : "";
        }

        /// <summary>Whether the current language is written right to left.</summary>
        public bool IsRtl()
        {
            EnsureInit();
            // Empty off the heap on a table baked before the field existed: read as left to right.
            return langRtl != null && _lang >= 0 && _lang < langRtl.Length && langRtl[_lang];
        }

        public int LanguageCount()
        {
            return langCodes == null ? 0 : langCodes.Length;
        }

        public string LanguageName(int index)
        {
            return langNames != null && index >= 0 && index < langNames.Length ? langNames[index] : "";
        }

        public string Get(int key)
        {
            EnsureInit();
            if (key < 0 || key >= keyCount || values == null) return "??";
            int i = _lang * keyCount + key;
            string s = i < values.Length ? values[i] : "";
            if (string.IsNullOrEmpty(s))
            {
                int d = defaultLang * keyCount + key;
                if (d < values.Length) s = values[d];
            }
            if (string.IsNullOrEmpty(s)) s = keys != null && key < keys.Length ? keys[key] : "??";
            return s;
        }

        /// <summary>Slow path for code that only has a key name (editor tools, debugging). Views use indices.</summary>
        public int IndexOfKey(string key)
        {
            if (keys == null) return -1;
            for (int i = 0; i < keys.Length; i++) if (keys[i] == key) return i;
            return -1;
        }

        // ---------------------------------------------------------------- fan-out

        public void Register(AuiView v)
        {
            if (v == null) return;
            for (int i = 0; i < _viewCount; i++) if (_views[i] == v) return;
            if (_viewCount >= _views.Length)
            {
                AuiView[] grown = new AuiView[_views.Length * 2];
                for (int i = 0; i < _viewCount; i++) grown[i] = _views[i];
                _views = grown;
            }
            _views[_viewCount++] = v;
        }

        // ---------------------------------------------------------------- theme variables

        // Variables set through the service are remembered so a view that starts later (a hidden
        // page, a spawned prefab) applies them from its own _AuiStart, which reads them back through
        // StyleVariableCount/Name/Value rather than being called into while it is still starting.
        private string[] _varNames = new string[8];
        private string[] _varValues = new string[8];
        private int _varCount;

        /// <summary>
        /// Set a :root variable ("accent" or "--accent") on every registered view, and on every view
        /// that starts later, so one call re-themes the whole world. Values are stylesheet text.
        /// </summary>
        public void SetStyleVariable(string varName, string value)
        {
            if (varName == null) return;
            varName = varName.Trim();
            if (!varName.StartsWith("--")) varName = "--" + varName;
            if (value == null) value = "";
            int at = -1;
            for (int i = 0; i < _varCount; i++) if (_varNames[i] == varName) { at = i; break; }
            if (at < 0)
            {
                if (_varCount >= _varNames.Length)
                {
                    string[] gn = new string[_varNames.Length * 2];
                    string[] gv = new string[_varNames.Length * 2];
                    for (int i = 0; i < _varCount; i++) { gn[i] = _varNames[i]; gv[i] = _varValues[i]; }
                    _varNames = gn; _varValues = gv;
                }
                at = _varCount++;
                _varNames[at] = varName;
            }
            _varValues[at] = value;
            for (int i = 0; i < _viewCount; i++)
                if (_views[i] != null) _views[i]._ApplyStyleVariable(varName, value);
        }

        /// <summary>The value set through this service, or null when the variable was never set here.</summary>
        public string GetStyleVariable(string varName)
        {
            if (varName == null) return null;
            varName = varName.Trim();
            if (!varName.StartsWith("--")) varName = "--" + varName;
            for (int i = 0; i < _varCount; i++) if (_varNames[i] == varName) return _varValues[i];
            return null;
        }

        public int StyleVariableCount() { return _varCount; }
        public string StyleVariableName(int i) { return i < 0 || i >= _varCount ? null : _varNames[i]; }
        public string StyleVariableValue(int i) { return i < 0 || i >= _varCount ? null : _varValues[i]; }

        public void SetLanguage(int index)
        {
            if (index < 0 || index >= LanguageCount()) return;
            _userChosen = true;
            Apply(index);
            PlayerPrefs.SetString(PD_KEY, langCodes[index]);
        }

        public void SetLanguageByCode(string code)
        {
            int i = ResolveIndex(code);
            if (i >= 0) SetLanguage(i);
        }

        /// <summary>Forget the player's pick and follow the client language again.</summary>
        public void ClearChoice()
        {
            _userChosen = false;
            PlayerPrefs.DeleteKey(PD_KEY);
            Apply(ResolveIndex(System.Globalization.CultureInfo.CurrentUICulture.Name));
        }

        private void Apply(int index)
        {
            if (index == _lang) return;
            _lang = index;
            for (int i = 0; i < _viewCount; i++)
                if (_views[i] != null) _views[i]._Retranslate();
        }

        // ---------------------------------------------------------------- detection

        private void EnsureInit()
        {
            if (_lang >= 0) return;
            if (langCodes == null || langCodes.Length == 0 || values == null || values.Length != langCodes.Length * keyCount)
            {
                Debug.LogError("[AUI] AuiLanguageService table is inconsistent; run AUI/Rebuild Language Table.");
                _lang = 0;
                return;
            }
            if (defaultLang < 0 || defaultLang >= langCodes.Length) defaultLang = 0;
            _lang = ResolveIndex(System.Globalization.CultureInfo.CurrentUICulture.Name);
            string saved = PlayerPrefs.GetString(PD_KEY, "");
            for (int i = 0; i < langCodes.Length; i++)
                if (langCodes[i] == saved) { _lang = i; _userChosen = true; break; }
        }

        private int ResolveIndex(string code)
        {
            if (langCodes == null || langCodes.Length == 0) return 0;
            if (string.IsNullOrEmpty(code)) return defaultLang;
            for (int i = 0; i < langCodes.Length; i++) if (langCodes[i] == code) return i;
            string b = Base(code);
            for (int i = 0; i < langCodes.Length; i++) if (langCodes[i] == b) return i;
            for (int i = 0; i < langCodes.Length; i++) if (Base(langCodes[i]) == b) return i;
            return defaultLang;
        }

        private string Base(string c)
        {
            int d = c.IndexOf("-", 0);
            return d < 0 ? c : c.Substring(0, d);
        }

        public void OnLanguageChanged(string language)
        {
            if (_userChosen) return;
            EnsureInit();
            Apply(ResolveIndex(language));
        }

        private void Start() { EnsureInit(); }
    }
}

// SPDX-License-Identifier: MPL-2.0
using System;
using Armagan.AUI.Core;
using UnityEngine;

namespace DeclarativeUGUI.Editor
{
    [Serializable]
    public sealed class ViewDiagnostic
    {
        public AuiSeverity severity;
        public string code;
        public string message;
        public string file;
        public int line;
        public int column;
        public int length;

        public static ViewDiagnostic From(AuiDiagnostic d, string assetPath) => new ViewDiagnostic
        {
            severity=d.Severity, code=d.Code, message=d.Message,
            file=AuthoringCompiler.AssetPath(assetPath,d.File) ?? d.File,
            line=d.Line, column=d.Column, length=d.Length
        };
        public override string ToString() => new AuiDiagnostic(severity,code,message,file,line,column,length).ToString();
    }

    public sealed class ViewSource : ScriptableObject
    {
        public string source;
        public ViewDiagnostic[] diagnostics;
        public bool hasErrors;
        public string preparationPhase;
        public string preparationKey;
        public string controllerSignature;
        public string[] bindings;
        public string[] handlers;
        public string[] dependencies;
        public long importMilliseconds;
    }
}

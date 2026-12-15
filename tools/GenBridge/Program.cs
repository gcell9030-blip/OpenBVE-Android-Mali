#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

class Program
{
    static string FormatType(Type t)
    {
        if (t == typeof(void)) return "void";
        if (t.IsByRef) return FormatType(t.GetElementType()!);
        if (t.IsArray)
        {
            string commas = new string(',', t.GetArrayRank() - 1);
            return $"{FormatType(t.GetElementType()!)}[{commas}]";
        }
        if (t.IsGenericType)
        {
            string defName = t.GetGenericTypeDefinition().FullName!;
            int tick = defName.IndexOf('`');
            if (tick >= 0) defName = defName.Substring(0, tick);
            defName = defName.Replace('+', '.');
            string args = string.Join(", ", t.GetGenericArguments().Select(FormatType));
            return $"global::{defName}<{args}>";
        }
        return "global::" + t.FullName!.Replace('+', '.');
    }

    static string GenerateOverrides(Type baseType, HashSet<string> skipSignatures)
    {
        var sb = new StringBuilder();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (var m in baseType.GetMethods(flags))
        {
            if (!m.IsAbstract || m.IsSpecialName) continue;
            var ps = m.GetParameters();
            string sigKey = $"{m.Name}({string.Join(",", ps.Select(p => p.ParameterType.Name))})";
            if (skipSignatures.Contains(sigKey)) continue;

            string access = m.IsPublic ? "public" : "protected";
            string retType = FormatType(m.ReturnType);
            var paramList = new List<string>();
            var bodyStmts = new List<string>();

            foreach (var p in ps)
            {
                Type pt = p.ParameterType;
                string mod = "";
                if (pt.IsByRef)
                {
                    pt = pt.GetElementType()!;
                    if (p.IsOut)
                    {
                        mod = "out ";
                        bodyStmts.Add($"@{p.Name} = default!;");
                    }
                    else mod = "ref ";
                }
                paramList.Add($"{mod}{FormatType(pt)} @{p.Name}");
            }

            if (m.ReturnType == typeof(string)) bodyStmts.Add("return string.Empty;");
            else if (m.ReturnType != typeof(void)) bodyStmts.Add("return default!;");

            sb.AppendLine($"            {access} override {retType} {m.Name}({string.Join(", ", paramList)}) {{ {string.Join(" ", bodyStmts)} }}");
        }

        foreach (var prop in baseType.GetProperties(flags))
        {
            var gm = prop.GetMethod;
            var sm = prop.SetMethod;
            bool absGet = gm != null && gm.IsAbstract;
            bool absSet = sm != null && sm.IsAbstract;
            if (!absGet && !absSet) continue;

            var refM = absGet ? gm! : sm!;
            string access = refM.IsPublic ? "public" : "protected";
            string propType = FormatType(prop.PropertyType);
            string defVal = prop.PropertyType == typeof(string) ? "string.Empty" : "default!";
            string acc = (absGet ? $"get => {defVal}; " : "") + (absSet ? "set { } " : "");
            sb.AppendLine($"            {access} override {propType} {prop.Name} {{ {acc}}}");
        }

        return sb.ToString();
    }

    static string BuildObjectFactoryOverrides(Type hostType, Type renType, HashSet<string> skipSignatures)
    {
        var sb = new StringBuilder();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (var m in hostType.GetMethods(flags))
        {
            if ((!m.IsVirtual && !m.IsAbstract) || m.IsFinal || m.IsSpecialName) continue;
            if (m.Name != "CreateStaticObject" && m.Name != "CreateDynamicObject") continue;

            var ps = m.GetParameters();
            string sigKey = $"{m.Name}({string.Join(",", ps.Select(p => p.ParameterType.Name))})";
            var renTarget = renType.GetMethods(flags)
                .Where(rm => rm.Name == m.Name && rm.ReturnType == m.ReturnType)
                .OrderBy(rm => Math.Abs(rm.GetParameters().Length - ps.Length))
                .FirstOrDefault();

            if (renTarget == null) continue;
            skipSignatures.Add(sigKey);

            string access = m.IsPublic ? "public" : "protected";
            string retType = FormatType(m.ReturnType);
            string paramDecl = string.Join(", ", ps.Select(p =>
            {
                string mod = p.ParameterType.IsByRef ? (p.IsOut ? "out " : "ref ") : "";
                Type pt = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
                return $"{mod}{FormatType(pt)} @{p.Name}";
            }));

            var used = new HashSet<int>();
            var mappedArgs = new List<string>();
            int unmatchedDoubleIdx = 0;

            foreach (var rp in renTarget.GetParameters())
            {
                int matchIdx = -1;
                for (int i = 0; i < ps.Length; i++)
                {
                    if (!used.Contains(i) && ps[i].ParameterType == rp.ParameterType)
                    {
                        matchIdx = i;
                        break;
                    }
                }
                if (matchIdx >= 0)
                {
                    used.Add(matchIdx);
                    var hp = ps[matchIdx];
                    string mod = hp.ParameterType.IsByRef ? (hp.IsOut ? "out " : "ref ") : "";
                    mappedArgs.Add($"{mod}@{hp.Name}");
                }
                else if (rp.ParameterType == typeof(double))
                {
                    mappedArgs.Add(unmatchedDoubleIdx == 0 ? "0.0" : "1000.0");
                    unmatchedDoubleIdx++;
                }
                else
                {
                    Type rpt = rp.ParameterType.IsByRef ? rp.ParameterType.GetElementType()! : rp.ParameterType;
                    mappedArgs.Add($"default({FormatType(rpt)})");
                }
            }

            string callArgs = string.Join(", ", mappedArgs);
            sb.AppendLine($"            {access} override {retType} {m.Name}({paramDecl})");
            sb.AppendLine("            {");
            sb.AppendLine("                try");
            sb.AppendLine("                {");
            if (m.ReturnType == typeof(void))
                sb.AppendLine($"                    if (Renderer != null) Renderer.{m.Name}({callArgs});");
            else
                sb.AppendLine($"                    return Renderer != null ? Renderer.{m.Name}({callArgs}) : default!;");
            sb.AppendLine("                }");
            sb.AppendLine("                catch (System.Exception _ofEx)");
            sb.AppendLine("                {");
            sb.AppendLine($"                    CrashLogger.Log(\"{m.Name} warning: \" + _ofEx.Message);");
            if (m.ReturnType != typeof(void))
                sb.AppendLine("                    return default!;");
            sb.AppendLine("                }");
            sb.AppendLine("            }");
        }
        return sb.ToString();
    }

    static string BuildMessageOverrides(Type hostType, HashSet<string> skipSignatures)
    {
        var sb = new StringBuilder();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (var m in hostType.GetMethods(flags))
        {
            if (m.Name != "AddMessage" && m.Name != "ReportProblem") continue;
            if ((!m.IsVirtual && !m.IsAbstract) || m.IsFinal) continue;
            var ps = m.GetParameters();
            if (ps.Any(p => p.ParameterType.IsByRef)) continue;

            skipSignatures.Add($"{m.Name}({string.Join(",", ps.Select(p => p.ParameterType.Name))})");
            string access = m.IsPublic ? "public" : "protected";
            string retType = FormatType(m.ReturnType);
            string paramDecl = string.Join(", ", ps.Select(p => $"{FormatType(p.ParameterType)} @{p.Name}"));
            var strParams = ps.Where(p => p.ParameterType == typeof(string)).Select(p => $"@{p.Name}").ToList();
            string msgExpr = strParams.Count > 0 ? string.Join(" + \" | \" + ", strParams) : "\"\"";

            sb.AppendLine($"            {access} override {retType} {m.Name}({paramDecl})");
            sb.AppendLine("            {");
            sb.AppendLine($"                string _msg = {msgExpr};");
            sb.AppendLine($"                CrashLogger.Log(\"[HOST_{m.Name}] \" + _msg);");
            sb.AppendLine("                if (!string.IsNullOrWhiteSpace(_msg)) OpenBveEngineBridge.LastHostError = _msg;");
            if (m.ReturnType != typeof(void)) sb.AppendLine("                return default!;");
            sb.AppendLine("            }");
        }
        return sb.ToString();
    }

    static string GetPluginLoadArgs(Type ifaceType, bool isRoutePlugin, bool hasTrainManager)
    {
        var m = ifaceType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.Name == "Load")
            .OrderByDescending(x => x.GetParameters().Length)
            .FirstOrDefault();
        if (m == null) return "h, fs, opts, ren";
        var callArgs = new List<string>();
        foreach (var p in m.GetParameters())
        {
            string tn = p.ParameterType.Name;
            string pn = p.Name ?? "";
            if (tn == "HostInterface") callArgs.Add("h");
            else if (tn == "FileSystem") callArgs.Add("fs");
            else if (tn == "BaseOptions") callArgs.Add("opts");
            else if (isRoutePlugin && hasTrainManager && (tn.Contains("TrainManager") || pn.IndexOf("train", StringComparison.OrdinalIgnoreCase) >= 0))
                callArgs.Add("(object?)_trainManager ?? ren");
            else if (p.ParameterType == typeof(object) || tn.Contains("Renderer") || pn.IndexOf("render", StringComparison.OrdinalIgnoreCase) >= 0)
                callArgs.Add("ren");
            else if (p.ParameterType == typeof(bool)) callArgs.Add("false");
            else callArgs.Add($"default({FormatType(p.ParameterType)})!");
        }
        return string.Join(", ", callArgs);
    }

    static bool IsPubliclyVisible(Type t)
    {
        if (t.IsNested)
            return t.IsNestedPublic && t.DeclaringType != null && IsPubliclyVisible(t.DeclaringType);
        return t.IsPublic;
    }

    static string BuildFieldWiringStatements(Type targetType, string targetExpr)
    {
        var lines = new List<string>();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var seen = new HashSet<string>();
        bool isDerivedThis = (targetExpr == "this");

        for (Type? t = targetType; t != null && t != typeof(object); t = t.BaseType)
        {
            if (!IsPubliclyVisible(t)) continue;
            foreach (var f in t.GetFields(flags | BindingFlags.DeclaredOnly))
            {
                if (f.IsInitOnly || f.IsLiteral || !seen.Add("F:" + f.Name)) continue;
                string ftn = f.FieldType.Name;
                string? valExpr = ftn == "HostInterface" ? "h"
                    : ftn == "BaseRenderer" ? "ren"
                    : ftn == "BaseOptions" ? "opts"
                    : ftn == "FileSystem" ? "fs"
                    : null;
                bool canDirectAccess = f.IsPublic || (f.IsFamily && isDerivedThis);
                if (valExpr != null)
                {
                    if (canDirectAccess)
                        lines.Add($"                try {{ {targetExpr}.{f.Name} = {valExpr}; }} catch {{ }}");
                    else
                        lines.Add($"                try {{ typeof({FormatType(t)}).GetField(\"{f.Name}\", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue({targetExpr}, {valExpr}); }} catch {{ }}");
                }
                else if (f.FieldType == typeof(string))
                {
                    if (canDirectAccess)
                        lines.Add($"                try {{ if ({targetExpr}.{f.Name} == null) {targetExpr}.{f.Name} = string.Empty; }} catch {{ }}");
                    else
                        lines.Add($"                try {{ var _fi = typeof({FormatType(t)}).GetField(\"{f.Name}\", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (_fi != null && _fi.GetValue({targetExpr}) == null) _fi.SetValue({targetExpr}, string.Empty); }} catch {{ }}");
                }
                else if (f.FieldType.IsArray && f.FieldType.GetArrayRank() == 1 && f.FieldType.GetElementType() != null && IsPubliclyVisible(f.FieldType.GetElementType()!))
                {
                    string elemTypeName = FormatType(f.FieldType.GetElementType()!);
                    if (canDirectAccess)
                        lines.Add($"                try {{ if ({targetExpr}.{f.Name} == null) {targetExpr}.{f.Name} = new {elemTypeName}[0]; }} catch {{ }}");
                    else
                        lines.Add($"                try {{ var _fi = typeof({FormatType(t)}).GetField(\"{f.Name}\", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (_fi != null && _fi.GetValue({targetExpr}) == null) _fi.SetValue({targetExpr}, new {elemTypeName}[0]); }} catch {{ }}");
                }
                else if (f.FieldType.GetConstructor(Type.EmptyTypes) != null && !f.FieldType.IsValueType && f.FieldType != typeof(string) && IsPubliclyVisible(f.FieldType))
                {
                    if (canDirectAccess)
                        lines.Add($"                try {{ if ({targetExpr}.{f.Name} == null) {targetExpr}.{f.Name} = new {FormatType(f.FieldType)}(); }} catch {{ }}");
                    else
                        lines.Add($"                try {{ var _fi = typeof({FormatType(t)}).GetField(\"{f.Name}\", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (_fi != null && _fi.GetValue({targetExpr}) == null) _fi.SetValue({targetExpr}, new {FormatType(f.FieldType)}()); }} catch {{ }}");
                }
            }

            foreach (var p in t.GetProperties(flags | BindingFlags.DeclaredOnly))
            {
                if (!p.CanWrite || p.GetIndexParameters().Length > 0 || !seen.Add("P:" + p.Name)) continue;
                var sm = p.GetSetMethod(true);
                if (sm == null) continue;
                string ptn = p.PropertyType.Name;
                string? valExpr = ptn == "HostInterface" ? "h"
                    : ptn == "BaseRenderer" ? "ren"
                    : ptn == "BaseOptions" ? "opts"
                    : ptn == "FileSystem" ? "fs"
                    : null;
                bool canDirectSet = sm.IsPublic || (sm.IsFamily && isDerivedThis);
                if (valExpr != null)
                {
                    if (canDirectSet)
                        lines.Add($"                try {{ {targetExpr}.{p.Name} = {valExpr}; }} catch {{ }}");
                    else
                        lines.Add($"                try {{ typeof({FormatType(t)}).GetProperty(\"{p.Name}\", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue({targetExpr}, {valExpr}); }} catch {{ }}");
                }
                else if (p.CanRead && p.GetMethod != null && (p.GetMethod.IsPublic || (p.GetMethod.IsFamily && isDerivedThis)) && canDirectSet &&
                         p.PropertyType == typeof(string))
                {
                    lines.Add($"                try {{ if ({targetExpr}.{p.Name} == null) {targetExpr}.{p.Name} = string.Empty; }} catch {{ }}");
                }
                else if (p.CanRead && p.GetMethod != null && (p.GetMethod.IsPublic || (p.GetMethod.IsFamily && isDerivedThis)) && canDirectSet &&
                         p.PropertyType.IsArray && p.PropertyType.GetArrayRank() == 1 && p.PropertyType.GetElementType() != null && IsPubliclyVisible(p.PropertyType.GetElementType()!))
                {
                    string elemTypeName = FormatType(p.PropertyType.GetElementType()!);
                    lines.Add($"                try {{ if ({targetExpr}.{p.Name} == null) {targetExpr}.{p.Name} = new {elemTypeName}[0]; }} catch {{ }}");
                }
                else if (p.CanRead && p.GetMethod != null && (p.GetMethod.IsPublic || (p.GetMethod.IsFamily && isDerivedThis)) && canDirectSet &&
                         p.PropertyType.GetConstructor(Type.EmptyTypes) != null && !p.PropertyType.IsValueType && p.PropertyType != typeof(string) && IsPubliclyVisible(p.PropertyType))
                {
                    lines.Add($"                try {{ if ({targetExpr}.{p.Name} == null) {targetExpr}.{p.Name} = new {FormatType(p.PropertyType)}(); }} catch {{ }}");
                }
            }
        }
        return string.Join("\n", lines);
    }

    static string BuildConstructorArgs(ConstructorInfo? ctor)
    {
        if (ctor == null) return "";
        return string.Join(", ", ctor.GetParameters().Select(p =>
        {
            string tn = p.ParameterType.Name;
            if (tn == "HostInterface") return "h";
            if (tn == "BaseRenderer") return "ren";
            if (tn == "BaseOptions") return "opts";
            if (tn == "FileSystem") return "fs";
            if (p.ParameterType == typeof(bool)) return "false";
            if (p.ParameterType == typeof(int)) return "0";
            if (p.ParameterType == typeof(string)) return "string.Empty";
            return $"default({FormatType(p.ParameterType)})!";
        }));
    }

    static void Main(string[] args)
    {
        string ws = args[0];
        string binDir = Path.Combine(ws, "src-openbve", "bin_release");
        var extraDirs = Directory.GetDirectories(Path.Combine(ws, "src-openbve"), "*", SearchOption.AllDirectories)
            .Append(binDir).ToList();

        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string asmName = new AssemblyName(e.Name).Name + ".dll";
            foreach (string d in extraDirs)
            {
                string candidate = Path.Combine(d, asmName);
                if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);
            }
            return null;
        };

        var apiAsm = Assembly.LoadFrom(Path.Combine(binDir, "OpenBveApi.dll"));
        var renAsm = Assembly.LoadFrom(Path.Combine(binDir, "LibRender2.dll"));
        var routeAsm = Assembly.LoadFrom(Path.Combine(binDir, "RouteManager2.dll"));

        var hostType = apiAsm.GetTypes().First(t => t.Name == "HostInterface");
        var optsType = apiAsm.GetTypes().First(t => t.Name == "BaseOptions");
        var fsType = apiAsm.GetTypes().First(t => t.Name == "FileSystem");
        var texType = apiAsm.GetTypes().First(t => t.FullName == "OpenBveApi.Textures.Texture");
        var mat4Type = apiAsm.GetTypes().First(t => t.FullName == "OpenBveApi.Math.Matrix4D");
        var unifiedObjType = apiAsm.GetTypes().First(t => t.FullName == "OpenBveApi.Objects.UnifiedObject");
        var renType = renAsm.GetTypes().First(t => t.Name == "BaseRenderer");
        var routeType = routeAsm.GetTypes().First(t => t.Name == "CurrentRoute");
        var tmBaseType = routeAsm.GetTypes().FirstOrDefault(t => t.Name == "TrainManagerBase" && !t.IsSealed);

        var skipHost = new HashSet<string>
        {
            "LoadTexture(Texture&,OpenGlTextureWrapMode)",
            "LoadTexture(String,TextureParameters,Texture&)",
            "LoadObject(String,Encoding,UnifiedObject&)",
            "LoadSound(String,Sound&)"
        };

        string hostMsg = BuildMessageOverrides(hostType, skipHost);
        string hostObj = BuildObjectFactoryOverrides(hostType, renType, skipHost);
        string hostAbs = GenerateOverrides(hostType, skipHost);
        string optsAbs = GenerateOverrides(optsType, new HashSet<string>());
        string renAbs = GenerateOverrides(renType, new HashSet<string>());

        var optCtor = optsType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
        string optBaseArgs = optCtor == null ? "" : string.Join(", ", optCtor.GetParameters().Select(p =>
            p.ParameterType.Name == "HostInterface" ? "h" : "default!"));

        var routeCtor = routeType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length).First();
        string routeArgs = BuildConstructorArgs(routeCtor);

        string tmClassDecl = "";
        string tmFieldDecl = "";
        string tmInitStmt = "";
        if (tmBaseType != null)
        {
            var tmCtor = tmBaseType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
            string tmBaseArgs = BuildConstructorArgs(tmCtor);
            string tmAbs = GenerateOverrides(tmBaseType, new HashSet<string>());
            string tmWiring = BuildFieldWiringStatements(tmBaseType, "this");
            tmFieldDecl = "        private static AndroidTrainManager? _trainManager;";
            tmInitStmt = "            try { _trainManager = new AndroidTrainManager(h, ren, opts, fs); } catch (System.Exception tmEx) { CrashLogger.Log(\"TrainManagerBase init warning: \" + tmEx.Message); }";
            tmClassDecl = $@"
        private class AndroidTrainManager : {FormatType(tmBaseType)}
        {{
            public AndroidTrainManager(global::OpenBveApi.Hosts.HostInterface h, global::LibRender2.BaseRenderer ren, global::OpenBveApi.BaseOptions opts, global::OpenBveApi.FileSystem.FileSystem fs) : base({tmBaseArgs})
            {{
{tmWiring}
            }}
{tmAbs}
        }}";
        }

        string optsWiring = BuildFieldWiringStatements(optsType, "this");
        string renWiring = BuildFieldWiringStatements(renType, "this");
        string hostWiring = BuildFieldWiringStatements(hostType, "this");
        string routeWiring = BuildFieldWiringStatements(routeType, "cr");

        var mat4Ctors = mat4Type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
        string mat4Body = mat4Ctors.Any(c => c.GetParameters().Length == 1 && c.GetParameters()[0].ParameterType == typeof(double[]))
            ? "return new global::OpenBveApi.Math.Matrix4D(new double[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44 });"
            : "return new global::OpenBveApi.Math.Matrix4D(m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44);";

        var pfType = apiAsm.GetType("OpenBveApi.Textures.PixelFormat")!;
        string pfMember = Enum.GetNames(pfType).FirstOrDefault(n => n.Contains("Alpha") || n.Contains("RGBA")) ?? "RGBAlpha";
        var texCtor = texType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(c => c.GetParameters().Length)
            .First(c => c.GetParameters().Length >= 4 && c.GetParameters()[0].ParameterType == typeof(int));
        var texArgs = new List<string> { "w", "h", $"global::OpenBveApi.Textures.PixelFormat.{pfMember}", "rgba" };
        foreach (var p in texCtor.GetParameters().Skip(4))
            texArgs.Add($"default({FormatType(p.ParameterType)})!");

        var createObjM = unifiedObjType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.Name == "CreateObject").OrderBy(x => x.GetParameters().Length).First();
        var coArgs = new List<string>();
        int dIdx = 0, tIdx = 0;
        foreach (var p in createObjM.GetParameters())
        {
            if (p.ParameterType.Name == "Vector3") coArgs.Add("pos");
            else if (p.ParameterType.Name == "Transformation") { coArgs.Add(tIdx++ == 0 ? "t0" : "t1"); }
            else if (p.ParameterType == typeof(int)) coArgs.Add("-1");
            else if (p.ParameterType == typeof(double)) { coArgs.Add(dIdx++ == 1 ? "1000.0" : "0.0"); }
            else if (p.ParameterType == typeof(bool)) coArgs.Add("false");
            else coArgs.Add($"default({FormatType(p.ParameterType)})");
        }

        string texLoadArgs = GetPluginLoadArgs(apiAsm.GetType("OpenBveApi.Textures.TextureInterface")!, false, false);
        string objLoadArgs = GetPluginLoadArgs(apiAsm.GetType("OpenBveApi.Objects.ObjectInterface")!, false, false);
        string sndLoadArgs = GetPluginLoadArgs(apiAsm.GetType("OpenBveApi.Sounds.SoundInterface")!, false, false);
        string rteLoadArgs = GetPluginLoadArgs(apiAsm.GetType("OpenBveApi.Routes.RouteInterface")!, true, tmBaseType != null);

        bool fsTakesHost = fsType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Any(m => m.Name == "FromCommandLineArgs" && m.GetParameters().Length == 2);
        string fsCall = fsTakesHost
            ? "var fs = global::OpenBveApi.FileSystem.FileSystem.FromCommandLineArgs(new string[0], h);"
            : "var fs = global::OpenBveApi.FileSystem.FileSystem.FromCommandLineArgs(new string[0]);";

        const BindingFlags instFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        string initTrack0Code = "";
        var tracksProp = routeType.GetProperty("Tracks", instFlags);
        var tracksField = routeType.GetField("Tracks", instFlags);
        Type? tracksDictType = tracksProp?.PropertyType ?? tracksField?.FieldType;
        if (tracksDictType != null && tracksDictType.IsGenericType)
        {
            Type trackValType = tracksDictType.GetGenericArguments()[1];
            if (trackValType.GetConstructor(Type.EmptyTypes) != null)
            {
                initTrack0Code = $"if (cr.Tracks != null && !cr.Tracks.ContainsKey(0)) cr.Tracks[0] = new {FormatType(trackValType)}();";
            }
        }

        var optAssigns = new List<string>();
        var candidateDefaults = new (string Name, string Expr)[]
        {
            ("ViewingDistance", "viewDistance > 100 ? viewDistance : 600"),
            ("HorizontalViewingAngle", "70.0 * System.Math.PI / 180.0"),
            ("VerticalViewingAngle", "45.0 * System.Math.PI / 180.0"),
            ("QuadTreeLeafSize", "50"),
            ("ObjectOptimizationBasicThreshold", "1000"),
            ("ObjectOptimizationFullThreshold", "250"),
            ("UseNewRenderer", "true"),
            ("EnableBveTsHacks", "true"),
            ("ForceLegacyOpenGL", "false"),
            ("ForceForwardsCompatibleContext", "false")
        };
        foreach (var (mName, mExpr) in candidateDefaults)
        {
            var pi = optsType.GetProperty(mName, instFlags);
            var fi = optsType.GetField(mName, instFlags);
            if ((pi != null && pi.CanWrite) || (fi != null && !fi.IsInitOnly && !fi.IsLiteral))
            {
                optAssigns.Add($"                {mName} = {mExpr};");
            }
        }
        string applyDefaultsBody = string.Join("\n", optAssigns);

        var renInitMethods = renType.GetMethods(instFlags)
            .Where(m => m.Name == "Initialize")
            .ToList();
        string preInitCode = renInitMethods.Any(m => m.GetParameters().Length == 0)
            ? "base.Initialize();"
            : "";
        var postInitMethod = renInitMethods
            .Where(m => m.GetParameters().Any(p => p.ParameterType.IsAssignableFrom(routeType)))
            .OrderBy(m => m.GetParameters().Length)
            .FirstOrDefault();
        string postInitCode = "";
        if (postInitMethod != null)
        {
            var pArgs = postInitMethod.GetParameters().Select(p =>
                p.ParameterType.IsAssignableFrom(routeType) ? "route" :
                p.ParameterType.Name == "HostInterface" ? "h" :
                p.ParameterType.Name == "BaseOptions" ? "opts" :
                p.ParameterType.Name == "FileSystem" ? "fs" :
                $"default({FormatType(p.ParameterType)})!");
            postInitCode = $"if (route != null) base.Initialize({string.Join(", ", pArgs)});";
        }

        var renderCallLines = new List<string>();
        var visProp = renType.GetProperty("VisibleObjects", instFlags);
        var visField = renType.GetField("VisibleObjects", instFlags);
        Type? visType = visProp?.PropertyType ?? visField?.FieldType;

        string BuildCallForMethod(string targetExpr, MethodInfo mi)
        {
            var argsList = new List<string>();
            foreach (var p in mi.GetParameters())
            {
                if (p.ParameterType == typeof(double) || p.ParameterType == typeof(float))
                    argsList.Add(p.ParameterType == typeof(float) ? "(float)dt" : "dt");
                else if (p.ParameterType == typeof(bool))
                    argsList.Add("true");
                else if (p.ParameterType == typeof(int))
                    argsList.Add("0");
                else
                    argsList.Add($"default({FormatType(p.ParameterType)})!");
            }
            return $"{targetExpr}.{mi.Name}({string.Join(", ", argsList)});";
        }

        if (visType != null)
        {
            var visMethods = visType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.DeclaringType != typeof(object) && !m.IsSpecialName)
                .ToList();

            var updM = visMethods
                .Where(m => m.Name.Contains("Update", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();
            if (updM != null)
                renderCallLines.Add("                    " + BuildCallForMethod("VisibleObjects", updM));

            var opaqueM = visMethods
                .Where(m => m.Name.Equals("RenderOpaque", StringComparison.OrdinalIgnoreCase) || m.Name.Equals("DrawOpaque", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();
            var alphaM = visMethods
                .Where(m => m.Name.Equals("RenderAlpha", StringComparison.OrdinalIgnoreCase) || m.Name.Equals("DrawAlpha", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();

            if (opaqueM != null)
                renderCallLines.Add("                    " + BuildCallForMethod("VisibleObjects", opaqueM));
            if (alphaM != null)
                renderCallLines.Add("                    " + BuildCallForMethod("VisibleObjects", alphaM));

            if (opaqueM == null && alphaM == null)
            {
                var genericRenderM = visMethods
                    .Where(m => m.Name.StartsWith("Render", StringComparison.OrdinalIgnoreCase) || m.Name.StartsWith("Draw", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(m => m.GetParameters().Length)
                    .FirstOrDefault();
                if (genericRenderM != null)
                    renderCallLines.Add("                    " + BuildCallForMethod("VisibleObjects", genericRenderM));
            }
        }

        if (renderCallLines.Count == 0)
        {
            var renRenderM = renType.GetMethods(instFlags)
                .Where(m => (m.Name == "RenderScene" || m.Name == "Render" || m.Name == "DoRenderScene") && !m.IsAbstract)
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();
            if (renRenderM != null)
                renderCallLines.Add("                " + BuildCallForMethod("base", renRenderM));
        }

        string renderBodyCode = renderCallLines.Count > 0
            ? "                if (VisibleObjects != null)\n                {\n                    try\n                    {\n" + string.Join("\n", renderCallLines) + "\n                    }\n                    catch (System.Exception _rndEx)\n                    {\n                        if (!_loggedRenderErr) { _loggedRenderErr = true; CrashLogger.Log(\"DoRender scene warning: \" + _rndEx); }\n                    }\n                }"
            : "";

        Directory.CreateDirectory(Path.Combine(ws, "app", "Bridge"));
        File.WriteAllText(Path.Combine(ws, "app", "Bridge", "AndroidOverrides.g.cs"), $@"#nullable enable
#pragma warning disable CS0612, CS0618
using System.Linq;
namespace OpenBveAndroid
{{
    public static partial class OpenBveEngineBridge
    {{
{tmFieldDecl}
{tmClassDecl}

        private static global::OpenBveApi.Math.Matrix4D ToOpenBveMatrix4D(global::OpenTK.Matrix4d m)
        {{
            {mat4Body}
        }}

        private static void PlaceUnifiedObject(global::OpenBveApi.Objects.UnifiedObject uObj, global::OpenBveApi.Math.Vector3 pos, global::OpenBveApi.Math.Vector3 dir, global::OpenBveApi.Math.Vector3 up, global::OpenBveApi.Math.Vector3 side)
        {{
            var t0 = new global::OpenBveApi.World.Transformation(dir, up, side);
            var t1 = new global::OpenBveApi.World.Transformation(dir, up, side);
            uObj.CreateObject({string.Join(", ", coArgs)});
        }}

        private static global::OpenBveApi.Textures.Texture? CreateTextureFromRgba(int w, int h, byte[] rgba)
        {{
            try {{ return new global::OpenBveApi.Textures.Texture({string.Join(", ", texArgs)}); }}
            catch {{ return null; }}
        }}

        private static global::OpenBveApi.Textures.Texture? DecodeTextureNative(string path)
        {{
            try
            {{
                using var decOpts = new global::Android.Graphics.BitmapFactory.Options {{ InPremultiplied = false }};
                using var bmp = global::Android.Graphics.BitmapFactory.DecodeFile(path, decOpts);
                if (bmp == null) return null;
                int w = bmp.Width, h = bmp.Height;
                int[] pixels = new int[w * h];
                bmp.GetPixels(pixels, 0, w, 0, 0, w, h);
                byte[] rgba = new byte[w * h * 4];
                for (int i = 0; i < pixels.Length; i++)
                {{
                    int c = pixels[i];
                    rgba[i * 4 + 0] = (byte)((c >> 16) & 0xFF);
                    rgba[i * 4 + 1] = (byte)((c >> 8) & 0xFF);
                    rgba[i * 4 + 2] = (byte)(c & 0xFF);
                    rgba[i * 4 + 3] = (byte)((c >> 24) & 0xFF);
                }}
                return CreateTextureFromRgba(w, h, rgba);
            }}
            catch {{ return null; }}
        }}

        private static global::OpenBveApi.FileSystem.FileSystem CreateAndroidFileSystem(global::OpenBveApi.Hosts.HostInterface h, string dataFolder, string settingsFolder, string appBase)
        {{
            {fsCall}
            fs.DataFolder = dataFolder;
            fs.SettingsFolder = settingsFolder;
            try
            {{
                const System.Reflection.BindingFlags _bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                foreach (var _f in typeof(global::OpenBveApi.FileSystem.FileSystem).GetFields(_bf))
                {{
                    if (_f.IsInitOnly || _f.IsLiteral) continue;
                    if (_f.FieldType == typeof(string) && (_f.Name.Contains(""Data"") || _f.Name.Contains(""Package"")))
                    {{
                        if (string.IsNullOrEmpty(_f.GetValue(fs) as string))
                            _f.SetValue(fs, dataFolder);
                    }}
                    else if (_f.FieldType == typeof(string[]) && _f.Name.Contains(""Data""))
                    {{
                        _f.SetValue(fs, new string[] {{ dataFolder }});
                    }}
                }}
            }}
            catch {{ }}
            return fs;
        }}

        private static {FormatType(routeType)} CreateCurrentRoute(global::OpenBveApi.Hosts.HostInterface h, global::LibRender2.BaseRenderer ren, global::OpenBveApi.BaseOptions opts, global::OpenBveApi.FileSystem.FileSystem fs)
        {{
            var cr = new {FormatType(routeType)}({routeArgs});
{routeWiring}
            try
            {{
                {initTrack0Code}
            }}
            catch {{ }}
            global::OpenBveApi.Hosts.HostInterface.AndroidFallbackRoute = cr;
            return cr;
        }}

        private static void LoadPlugins(global::OpenBveApi.Hosts.HostInterface h, global::OpenBveApi.FileSystem.FileSystem fs, global::OpenBveApi.BaseOptions opts, global::LibRender2.BaseRenderer ren)
        {{
{tmInitStmt}
            TexPlugins.Clear(); ObjPlugins.Clear(); SndPlugins.Clear(); RoutePlugins.Clear();
            string[] names = {{ ""Texture.BmpGifJpegPngTiff"", ""Texture.Dds"", ""Object.CsvB3d"", ""Object.DirectX"", ""Object.Animated"", ""Sound.RiffWave"", ""Route.CsvRw"", ""Route.Bve5"" }};
            foreach (string asmName in names)
            {{
                try
                {{
                    var asm = System.Reflection.Assembly.Load(asmName);
                    foreach (var t in asm.GetTypes())
                    {{
                        if (t.IsAbstract || !t.IsPublic) continue;
                        if (typeof(global::OpenBveApi.Textures.TextureInterface).IsAssignableFrom(t))
                        {{
                            var p = (global::OpenBveApi.Textures.TextureInterface)System.Activator.CreateInstance(t)!;
                            p.Load({texLoadArgs});
                            TexPlugins.Add(p);
                        }}
                        else if (typeof(global::OpenBveApi.Objects.ObjectInterface).IsAssignableFrom(t))
                        {{
                            var p = (global::OpenBveApi.Objects.ObjectInterface)System.Activator.CreateInstance(t)!;
                            p.Load({objLoadArgs});
                            ObjPlugins.Add(p);
                        }}
                        else if (typeof(global::OpenBveApi.Sounds.SoundInterface).IsAssignableFrom(t))
                        {{
                            var p = (global::OpenBveApi.Sounds.SoundInterface)System.Activator.CreateInstance(t)!;
                            p.Load({sndLoadArgs});
                            SndPlugins.Add(p);
                        }}
                        else if (typeof(global::OpenBveApi.Routes.RouteInterface).IsAssignableFrom(t))
                        {{
                            var p = (global::OpenBveApi.Routes.RouteInterface)System.Activator.CreateInstance(t)!;
                            p.Load({rteLoadArgs});
                            RoutePlugins.Add(p);
                        }}
                    }}
                }}
                catch (System.Exception ex) {{ CrashLogger.Log($""Plugin {{asmName}} warning: {{ex.Message}}""); }}
            }}
        }}

        private partial class AndroidOptions
        {{
            public AndroidOptions(global::OpenBveApi.Hosts.HostInterface h) : base({optBaseArgs}) {{ }}
            public void InitAndroidFields(global::OpenBveApi.Hosts.HostInterface h, global::OpenBveApi.BaseOptions opts, global::OpenBveApi.FileSystem.FileSystem fs)
            {{
{optsWiring}
            }}
            public void ApplyAndroidDefaults(int viewDistance)
            {{
{applyDefaultsBody}
            }}
{optsAbs}
        }}

        private partial class AndroidRenderer
        {{
            private global::OpenBveApi.Hosts.HostInterface? _h;
            private global::OpenBveApi.BaseOptions? _opts;
            private global::OpenBveApi.FileSystem.FileSystem? _fs;

            public void InitAndroidFields(global::OpenBveApi.Hosts.HostInterface h, global::OpenBveApi.BaseOptions opts, global::OpenBveApi.FileSystem.FileSystem fs)
            {{
                _h = h;
                _opts = opts;
                _fs = fs;
                var ren = this;
{renWiring}
                try
                {{
                    if (this.Screen == null)
                    {{
                        var scrProp = this.GetType().GetProperty(""Screen"", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        var scrField = this.GetType().GetField(""Screen"", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        System.Type? scrType = scrProp?.PropertyType ?? scrField?.FieldType;
                        if (scrType != null)
                        {{
                            object? scrInst = null;
                            var ctor = scrType.GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                                .OrderBy(c => c.GetParameters().Length).FirstOrDefault();
                            if (ctor != null)
                            {{
                                var cargs = ctor.GetParameters().Select(p =>
                                    p.ParameterType == typeof(int) ? (object)1536 :
                                    p.ParameterType == typeof(double) ? (object)1536.0 :
                                    p.ParameterType == typeof(bool) ? (object)false :
                                    p.ParameterType == typeof(string) ? (object)string.Empty :
                                    (p.ParameterType.IsValueType ? System.Activator.CreateInstance(p.ParameterType) : null)).ToArray();
                                scrInst = ctor.Invoke(cargs);
                            }}
                            else
                            {{
                                scrInst = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(scrType);
                            }}
                            if (scrInst != null)
                            {{
                                if (scrField != null) scrField.SetValue(this, scrInst);
                                else if (scrProp != null && scrProp.CanWrite) scrProp.SetValue(this, scrInst);
                            }}
                        }}
                    }}
                    if (this.Screen != null)
                    {{
                        if (this.Screen.Width <= 0) this.Screen.Width = 1536;
                        if (this.Screen.Height <= 0) this.Screen.Height = 720;
                    }}
                }}
                catch (System.Exception scrEx) {{ CrashLogger.Log(""Screen init warning: "" + scrEx.Message); }}
            }}
            public void SetAndroidRoute(object? route)
            {{
                if (route == null) return;
                const System.Reflection.BindingFlags _bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                for (System.Type? t = this.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {{
                    foreach (var f in t.GetFields(_bf | System.Reflection.BindingFlags.DeclaredOnly))
                    {{
                        if (!f.IsInitOnly && f.FieldType.IsInstanceOfType(route))
                        {{
                            try {{ f.SetValue(this, route); }} catch {{ }}
                        }}
                    }}
                    foreach (var p in t.GetProperties(_bf | System.Reflection.BindingFlags.DeclaredOnly))
                    {{
                        if (p.CanWrite && p.GetIndexParameters().Length == 0 && p.PropertyType.IsInstanceOfType(route))
                        {{
                            try {{ p.SetValue(this, route); }} catch {{ }}
                        }}
                    }}
                }}
            }}
            public void CallPreInitialize()
            {{
                try {{ {preInitCode} }}
                catch (System.Exception preEx) {{ CrashLogger.Log(""BaseRenderer.Initialize() warning: "" + preEx); }}
                if (_h != null && _opts != null && _fs != null)
                    InitAndroidFields(_h, _opts, _fs);
            }}
            public void CallPostInitialize({FormatType(routeType)}? route)
            {{
                var h = _h!;
                var opts = _opts!;
                var fs = _fs!;
                SetAndroidRoute(route);
                try {{ {postInitCode} }}
                catch (System.Exception postEx) {{ CrashLogger.Log(""BaseRenderer.Initialize(route) warning: "" + postEx); }}
                SetAndroidRoute(route);
            }}
            private bool _loggedRenderErr = false;
            public void DoRender(double dt)
            {{
                global::OpenTK.Graphics.OpenGL.GL.Disable(global::OpenTK.Graphics.OpenGL.EnableCap.CullFace);
                global::OpenTK.Graphics.OpenGL.GL.Enable(global::OpenTK.Graphics.OpenGL.EnableCap.Blend);
                global::OpenTK.Graphics.OpenGL.GL.BlendFunc(global::OpenTK.Graphics.OpenGL.BlendingFactor.SrcAlpha, global::OpenTK.Graphics.OpenGL.BlendingFactor.OneMinusSrcAlpha);
                if (Camera != null)
                {{
                    try {{ UpdateViewport((global::LibRender2.Viewports.ViewportChangeMode)0); }} catch {{ }}
                    var pos = Camera.AbsolutePosition;
                    var dir = Camera.AbsoluteDirection;
                    var up = Camera.AbsoluteUp;
                    double fov = Camera.VerticalViewingAngle > 0.05 ? Camera.VerticalViewingAngle : (45.0 * System.Math.PI / 180.0);
                    double farDist = Camera.ForwardViewingDistance > 50.0 ? Camera.ForwardViewingDistance : 1000.0;
                    int scrW = (Screen != null && Screen.Width > 0) ? Screen.Width : 1536;
                    int scrH = (Screen != null && Screen.Height > 0) ? Screen.Height : 720;
                    var proj = global::OpenTK.Matrix4d.CreatePerspectiveFieldOfView(fov, (double)scrW / System.Math.Max(1, scrH), 0.5, farDist);
                    var view = new global::OpenTK.Matrix4d(1.0, 0.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0, 0.0, 0.0, 1.0) * global::OpenTK.Matrix4d.LookAt(pos.X, pos.Y, -pos.Z, pos.X + dir.X, pos.Y + dir.Y, -(pos.Z + dir.Z), up.X, up.Y, -up.Z);
                    CurrentProjectionMatrix = ToOpenBveMatrix4D(proj);
                    CurrentViewMatrix = ToOpenBveMatrix4D(view);
                    global::OpenTK.Graphics.OpenGL.GL.MatrixMode(global::OpenTK.Graphics.OpenGL.MatrixMode.Projection);
                    global::OpenTK.Graphics.OpenGL.GL.LoadMatrix(ref proj);
                    global::OpenTK.Graphics.OpenGL.GL.MatrixMode(global::OpenTK.Graphics.OpenGL.MatrixMode.Modelview);
                    global::OpenTK.Graphics.OpenGL.GL.LoadMatrix(ref view);
                    if (DefaultShader != null)
                    {{
                        try
                        {{
                            DefaultShader.Activate();
                            DefaultShader.SetCurrentProjectionMatrix(CurrentProjectionMatrix);
                            DefaultShader.SetCurrentModelViewMatrix(CurrentViewMatrix);
                            DefaultShader.SetCurrentTextureMatrix(global::OpenBveApi.Math.Matrix4D.Identity);
                            DefaultShader.SetTexture(0);
                            DefaultShader.SetOpacity(1.0f);
                            DefaultShader.SetBrightness(1.0f);
                            DefaultShader.SetIsLight(false);
                        }}
                        catch {{ }}
                    }}
                }}
{renderBodyCode}
                try
                {{
                    if (VisibleObjects != null)
                    {{
                        var voType = VisibleObjects.GetType();
                        foreach (var m in voType.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                        {{
                            if (m.DeclaringType == typeof(object) || m.IsSpecialName) continue;
                            if (!m.Name.StartsWith(""Render"", System.StringComparison.OrdinalIgnoreCase) &&
                                !m.Name.StartsWith(""Draw"", System.StringComparison.OrdinalIgnoreCase)) continue;
                            var ps = m.GetParameters();
                            if (ps.Length == 0)
                            {{
                                m.Invoke(VisibleObjects, null);
                            }}
                            else if (ps.Length == 1 && (ps[0].ParameterType == typeof(double) || ps[0].ParameterType == typeof(float)))
                            {{
                                m.Invoke(VisibleObjects, new object[] {{ ps[0].ParameterType == typeof(float) ? (object)(float)dt : (object)dt }});
                            }}
                        }}
                    }}
                }}
                catch (System.Exception _dynEx)
                {{
                    if (!_loggedRenderErr) {{ _loggedRenderErr = true; CrashLogger.Log(""DoRender dyn warning: "" + _dynEx); }}
                }}
            }}
{renAbs}
        }}

        private partial class AndroidHost
        {{
            public void InitAndroidFields(global::OpenBveApi.Hosts.HostInterface h, global::OpenBveApi.BaseOptions opts, global::OpenBveApi.FileSystem.FileSystem fs)
            {{
                global::OpenBveApi.Hosts.HostInterface.AndroidFallbackHost = this;
                var ren = Renderer!;
{hostWiring}
            }}
            public void InitAndroidHostTextures() {{ }}
{hostMsg}
{hostObj}
{hostAbs}
        }}
    }}
}}
");
        Console.WriteLine("BaseRenderer methods: " + string.Join(", ", renType.GetMethods(instFlags).Where(m => m.DeclaringType != typeof(object) && !m.IsSpecialName).Select(m => m.Name).Distinct()));
        if (visType != null)
            Console.WriteLine("VisibleObjects methods: " + string.Join(", ", visType.GetMethods(instFlags).Where(m => m.DeclaringType != typeof(object) && !m.IsSpecialName).Select(m => m.Name).Distinct()));
        Console.WriteLine("AndroidOverrides.g.cs generated cleanly.");
    }
}

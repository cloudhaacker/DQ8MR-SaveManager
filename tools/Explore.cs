using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Explore.exe <dll> <dir> ns <prefix>        list types in namespace prefix
// Explore.exe <dll> <dir> members <type>      list fields, properties, methods
// Explore.exe <dll> <dir> il <type> <method>  dump IL of every overload
// Explore.exe <dll> <dir> str <text>          methods containing a string literal
// Explore.exe <dll> <dir> calls <text>        methods calling/using member matching text
class Explore
{
    static void Main(string[] a)
    {
        var rp = new DefaultAssemblyResolver();
        rp.AddSearchDirectory(a[1]);
        var asm = AssemblyDefinition.ReadAssembly(a[0], new ReaderParameters { AssemblyResolver = rp });
        string mode = a[2], needle = a[3];
        var types = asm.MainModule.GetTypes().ToList();
        if (mode == "ns")
        {
            foreach (var t in types) if (t.FullName.StartsWith(needle)) Console.WriteLine(t.FullName + " : " + (t.BaseType?.FullName ?? ""));
            return;
        }
        if (mode == "members")
        {
            foreach (var t in types.Where(x => x.FullName == needle || x.Name == needle))
            {
                Console.WriteLine("== " + t.FullName + " : " + t.BaseType?.FullName + (t.HasInterfaces ? " [" + string.Join(",", t.Interfaces.Select(i => i.InterfaceType.Name)) + "]" : ""));
                foreach (var f in t.Fields) Console.WriteLine("  F " + (f.IsStatic ? "static " : "") + f.FieldType.FullName + " " + f.Name + (f.HasConstant ? " = " + f.Constant : ""));
                foreach (var p in t.Properties) Console.WriteLine("  P " + p.PropertyType.FullName + " " + p.Name);
                foreach (var m in t.Methods) Console.WriteLine("  M " + (m.IsStatic ? "static " : "") + (m.IsVirtual ? "virtual " : "") + m.ReturnType.FullName + " " + m.Name + "(" + string.Join(", ", m.Parameters.Select(p => p.ParameterType.FullName + " " + p.Name)) + ")");
            }
            return;
        }
        if (mode == "il")
        {
            foreach (var t in types.Where(x => x.FullName == needle || x.Name == needle))
                foreach (var m in t.Methods.Where(x => x.Name == a[4] && x.HasBody))
                {
                    Console.WriteLine("== " + m.FullName);
                    foreach (var i in m.Body.Instructions) Console.WriteLine("  " + Fmt(i));
                }
            return;
        }
        foreach (var t in types)
            foreach (var m in t.Methods)
            {
                if (!m.HasBody) continue;
                foreach (var i in m.Body.Instructions)
                {
                    string op = null;
                    if (mode == "str") op = i.Operand as string;
                    else op = i.Operand is MethodReference mr ? mr.DeclaringType.FullName + "." + mr.Name : i.Operand is FieldReference fr ? fr.DeclaringType.FullName + "." + fr.Name : null;
                    if (op != null && op.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                        Console.WriteLine(t.FullName + "." + m.Name + "  ->  " + op.Replace("\n", "\\n"));
                }
            }
    }
    static string Fmt(Instruction i)
    {
        string op = "";
        if (i.Operand is MethodReference mr) op = mr.DeclaringType.Name + "." + mr.Name + "(" + string.Join(",", mr.Parameters.Select(p => p.ParameterType.Name)) + ")";
        else if (i.Operand is FieldReference fr) op = fr.DeclaringType.Name + "." + fr.Name;
        else if (i.Operand is string s) op = "\"" + s.Replace("\n", "\\n") + "\"";
        else if (i.Operand is Instruction ti) op = "IL_" + ti.Offset.ToString("x4");
        else if (i.Operand is TypeReference tr) op = tr.FullName;
        else if (i.Operand != null) op = i.Operand.ToString();
        return "IL_" + i.Offset.ToString("x4") + ": " + i.OpCode + " " + op;
    }
}

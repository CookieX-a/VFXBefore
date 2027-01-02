using System;
using System.Collections.Generic;
using System.Reflection;

namespace HarmonyLib
{
    public enum MethodType { Normal = 0, Getter = 1, Setter = 2 }

    public class HarmonyAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyPatch : HarmonyAttribute
    {
        public HarmonyPatch() => throw null;
        public HarmonyPatch(Type declaringType, string methodName) => throw null;
        public HarmonyPatch(Type declaringType, string methodName, MethodType methodType) => throw null;
    }

    public class Harmony
    {
        public Harmony(string id) => throw null;
        public PatchClassProcessor CreateClassProcessor(Type type) => throw null;
        public void UnpatchAll(string harmonyID = null) => throw null;
    }

    public class PatchClassProcessor
    {
        public List<MethodInfo> Patch() => throw null;
    }

    public static class AccessTools
    {
        public static Type TypeByName(string name) => throw null;
        public static PropertyInfo Property(Type type, string name) => throw null;
        public static MethodInfo DeclaredMethod(Type type, string name, Type[] parameters = null, Type[] generics = null) => throw null;
    }
}

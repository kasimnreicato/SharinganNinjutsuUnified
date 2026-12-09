using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Reflection.Emit;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjaMapComponents225
    {
        private sealed class Entry<T> where T:MapComponent
        {
            internal T value;internal List<MapComponent> list;internal int count,index,version;
        }
        private static class Cache<T> where T:MapComponent
        {
            internal static readonly ConditionalWeakTable<Map,Entry<T>> maps=new ConditionalWeakTable<Map,Entry<T>>();
            internal static readonly ConditionalWeakTable<Map,Entry<T>>.CreateValueCallback create=map=>new Entry<T>();
        }
        private sealed class GameEntry<T> where T:GameComponent
        {internal T value;internal List<GameComponent> list;internal int count,index,version;}
        private static class ListVersion<T>
        {
#if RIMWORLD_1_7
            internal static readonly bool Supported=true;
            [UnsafeAccessor(UnsafeAccessorKind.Field,Name="_version")]
            internal static extern ref int Read(List<T> list);
#else
            static readonly Func<List<T>,int> reader=CreateReader();
            internal static bool Supported=>reader!=null;
            internal static int Read(List<T> list)=>reader(list);
            static Func<List<T>,int> CreateReader()
            {
                try{
                    var field=typeof(List<T>).GetField("_version",BindingFlags.Instance|BindingFlags.NonPublic);if(field==null)return null;
                    var method=new DynamicMethod("NinjaListVersion225",typeof(int),new[]{typeof(List<T>)},typeof(NinjaMapComponents225).Module,true);
                    var il=method.GetILGenerator();il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldfld,field);il.Emit(OpCodes.Ret);
                    return (Func<List<T>,int>)method.CreateDelegate(typeof(Func<List<T>,int>));
                }catch{return null;}
            }
#endif
        }
        private static class GameCache<T> where T:GameComponent
        {internal static readonly ConditionalWeakTable<Game,GameEntry<T>> games=new ConditionalWeakTable<Game,GameEntry<T>>();internal static readonly ConditionalWeakTable<Game,GameEntry<T>>.CreateValueCallback create=game=>new GameEntry<T>();}
        public static T Get<T>(Game game) where T:GameComponent
        {
            if(game==null)return null;var cache=GameCache<T>.games;
            if(!ListVersion<GameComponent>.Supported)return game.GetComponent<T>();
            cache.TryGetValue(game,out var entry);
            int version=ListVersion<GameComponent>.Read(game.components);
            if(entry!=null&&ReferenceEquals(entry.list,game.components)&&entry.version==version)return entry.value;
            T value=game.GetComponent<T>();if(value==null){cache.Remove(game);return null;}
            if(entry==null)entry=cache.GetValue(game,GameCache<T>.create);
            entry.value=value;entry.list=game.components;entry.count=game.components.Count;entry.index=game.components.IndexOf(value);
            entry.version=version;
            return value;
        }
        // Components remain in the native list: load/save, drawing and other
        // mods' GetComponent calls retain their original behavior.
        public static T Get<T>(Map map) where T:MapComponent
        {
            if(map==null)return null;
            if(!ListVersion<MapComponent>.Supported)return map.GetComponent<T>();
            var cache=Cache<T>.maps;
            cache.TryGetValue(map,out var entry);
            int version=ListVersion<MapComponent>.Read(map.components);
            if(entry!=null&&ReferenceEquals(entry.list,map.components)&&entry.version==version)return entry.value;
            T value=map.GetComponent<T>();
            if(value==null){cache.Remove(map);return null;}
            if(entry==null)entry=cache.GetValue(map,Cache<T>.create);
            entry.value=value;entry.list=map.components;entry.count=map.components.Count;entry.index=map.components.IndexOf(value);
            entry.version=version;
            return value;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace DigitalLogistics.Patch
{
    internal static class DecodeItemUidPatch
    {
        [ThreadStatic] private static List<SaveItemNode> decoding;
        [ThreadStatic] private static int requestedUid;

        internal static GameItem DecodeNodes(List<SaveItemNode> nodes)
        {
            var previous = decoding;
            decoding = nodes;
            try { return SaveManager.DecodeNodes(nodes); }
            finally { decoding = previous; }
        }

        private static GameItem CreateDecodedItem(SaveItemNode node, bool owned, List<SaveItemNode> nodes)
        {
            if (!ReferenceEquals(decoding, nodes)) return DirectoryMaster.Item(node.identifier, owned);
            int previous = requestedUid;
            requestedUid = node.uniqueId;
            try { return DirectoryMaster.Item(node.identifier, owned); }
            finally { requestedUid = previous; }
        }

        private static GameItem CreateItem(string identifier)
        {
            int uid = requestedUid;
            requestedUid = 0;
            var item = DirectoryMaster.Create<GameItem>(identifier);
            if (item != null && uid != 0) item.uniqueId = uid;
            return item;
        }

        [HarmonyPatch(typeof(SaveManager), "DecodeNodesInternal")]
        private static class Decode
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var codes = instructions.ToList();
                var factory = AccessTools.Method(typeof(DirectoryMaster), nameof(DirectoryMaster.Item),
                    new[] { typeof(string), typeof(bool) });
                var identifier = AccessTools.Field(typeof(SaveItemNode), nameof(SaveItemNode.identifier));
                int call = codes.FindIndex(code => code.Calls(factory));
                if (call < 2 || !codes[call - 2].LoadsField(identifier) || codes[call - 1].opcode != OpCodes.Ldc_I4_1)
                    throw new InvalidOperationException("Could not locate the item factory in SaveManager.DecodeNodesInternal.");

                codes[call - 2].opcode = OpCodes.Nop;
                codes[call - 2].operand = null;
                codes[call].opcode = OpCodes.Ldarg_0;
                codes[call].operand = null;
                codes.Insert(call + 1, CodeInstruction.Call(typeof(DecodeItemUidPatch), nameof(CreateDecodedItem)));
                return codes;
            }
        }

        [HarmonyPatch(typeof(DirectoryMaster), nameof(DirectoryMaster.Item), typeof(string), typeof(bool))]
        private static class Factory
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var codes = instructions.ToList();
                var create = AccessTools.Method(typeof(DirectoryMaster), nameof(DirectoryMaster.Create),
                    new[] { typeof(string) }, new[] { typeof(GameItem) });
                int call = codes.FindIndex(code => code.Calls(create));
                if (call < 0) throw new InvalidOperationException("Could not locate DirectoryMaster.Create<GameItem>.");
                codes[call].operand = AccessTools.Method(typeof(DecodeItemUidPatch), nameof(CreateItem));
                return codes;
            }
        }
    }
}

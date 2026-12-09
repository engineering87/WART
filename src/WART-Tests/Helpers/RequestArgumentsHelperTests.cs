// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using Microsoft.AspNetCore.Http;
using System.Text.Json;
using WART_Core.Entity;
using WART_Core.Helpers;

namespace WART_Tests.Helpers
{
    public class RequestArgumentsHelperTests
    {
        private sealed class Node
        {
            public string Name { get; set; } = "n";
            public Node? Self { get; set; }
        }

        private sealed class Throwing
        {
            public int Value => throw new InvalidOperationException("boom");
        }

        [Fact]
        public void Skips_Infrastructure_Arguments_And_Keeps_Payload()
        {
            var args = new Dictionary<string, object>
            {
                ["id"] = 5,
                ["ct"] = new CancellationTokenSource().Token,
                ["ctx"] = new DefaultHttpContext()
            };

            var snapshot = RequestArgumentsHelper.BuildSnapshot(args!);

            Assert.Single(snapshot);
            Assert.Equal(5, snapshot["id"]!.GetValue<int>());
        }

        [Fact]
        public void NonSerializable_Argument_Does_Not_Wipe_Whole_Payload()
        {
            var args = new Dictionary<string, object>
            {
                ["id"] = 7,
                ["bad"] = new Throwing()
            };

            var evt = new WartEvent(RequestArgumentsHelper.BuildSnapshot(args!), null!, "GET", "/x", "127.0.0.1");

            using var doc = JsonDocument.Parse(evt.JsonRequestPayload);
            Assert.Equal(7, doc.RootElement.GetProperty("id").GetInt32());
            Assert.False(doc.RootElement.TryGetProperty("bad", out _));
        }

        [Fact]
        public void Cyclic_Graph_Is_Serialized()
        {
            var node = new Node();
            node.Self = node;

            var snapshot = RequestArgumentsHelper.BuildSnapshot(new Dictionary<string, object> { ["node"] = node }!);

            Assert.Equal("n", snapshot["node"]!["Name"]!.GetValue<string>());
        }

        [Fact]
        public void ShouldSkip_Predicate_Excludes_Arguments()
        {
            var args = new Dictionary<string, object> { ["a"] = 1, ["b"] = 2 };

            var snapshot = RequestArgumentsHelper.BuildSnapshot(args!, (name, _) => name == "b");

            Assert.True(snapshot.ContainsKey("a"));
            Assert.False(snapshot.ContainsKey("b"));
        }
    }
}

using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class RoomTests
    {
        LayoutHistory h;
        string[] walls;
        static readonly Vector2 Inside = new(2, 2);

        // A closed 4 x 4 square; with a door in its bottom wall unless asked otherwise.
        [SetUp]
        public void SetUp() => Square(door: true);

        void Square(bool door)
        {
            h = new LayoutHistory();
            var corners = new Vector2[] { new(0, 0), new(4, 0), new(4, 4), new(0, 4) };
            walls = Enumerable.Range(0, 4).Select(i => h.Execute(new AddWall(corners[i], corners[(i + 1) % 4], 0.2f, 2.7f)).WallId).ToArray();
            if (door) h.Execute(new AddOpening(walls[0], OpeningKind.Door, new OpeningShape { Offset = 1, Width = 1, Height = 2.1f }));
        }

        string Refusal(LayoutCommand c) => Assert.Throws<LayoutException>(() => h.Execute(c)).Message;

        [Test]
        public void ARoomInAnEnclosedSpaceWithADoorIsAdded()
        {
            var id = h.Execute(new AddRoom("Kitchen", Inside)).RoomId;
            var room = h.Layout.GetRoom(id);
            Assert.AreEqual("Kitchen", room.Name);
            var space = h.Layout.SpaceOf(room);
            Assert.NotNull(space);
            Assert.AreEqual(1, space.Doors.Count);
            Assert.AreEqual(walls[0], space.Doors[0].WallId);
        }

        [Test]
        public void ARoomOutsideAnyEnclosedSpaceIsRefused()
        {
            StringAssert.Contains("enclose", Refusal(new AddRoom("Yard", new Vector2(9, 9))));
            Assert.IsEmpty(h.Layout.Rooms);
        }

        [Test]
        public void ARoomInASpaceWithoutADoorIsRefused()
        {
            Square(door: false);
            StringAssert.Contains("door", Refusal(new AddRoom("Vault", Inside)));
        }

        [Test]
        public void ASpaceHoldsOneRoom()
        {
            h.Execute(new AddRoom("Kitchen", Inside));
            StringAssert.Contains("Kitchen", Refusal(new AddRoom("Pantry", new Vector2(1, 1))));
        }

        [Test]
        public void NamesMustBeGivenShortAndUniqueIgnoringCase()
        {
            StringAssert.Contains("name", Refusal(new AddRoom("  ", Inside)));
            StringAssert.Contains("32", Refusal(new AddRoom(new string('a', 33), Inside)));
            var id = h.Execute(new AddRoom(new string('a', 32), Inside)).RoomId;

            h.Execute(new AddWall(new Vector2(4, 0), new Vector2(8, 0), 0.2f, 2.7f));
            h.Execute(new AddWall(new Vector2(8, 0), new Vector2(8, 4), 0.2f, 2.7f));
            var top = h.Execute(new AddWall(new Vector2(8, 4), new Vector2(4, 4), 0.2f, 2.7f)).WallId;
            h.Execute(new AddOpening(top, OpeningKind.Door, new OpeningShape { Offset = 1, Width = 1, Height = 2.1f }));
            StringAssert.Contains("already", Refusal(new AddRoom(new string('A', 32), new Vector2(6, 2))));
            h.Execute(new AddRoom("Study", new Vector2(6, 2)));

            StringAssert.Contains("already", Refusal(new RenameRoom(id, "STUDY")));
            h.Execute(new RenameRoom(id, "Hall"));
            h.Execute(new RenameRoom(id, "HALL"));
            Assert.AreEqual("HALL", h.Layout.GetRoom(id).Name);
        }

        [Test]
        public void AGapMakesARoomOpenAndClosingItRestoresTheSpace()
        {
            var id = h.Execute(new AddRoom("Kitchen", Inside)).RoomId;
            var wall = h.Layout.GetWall(walls[2]);
            Vector2 from = wall.Start.Position, to = wall.End.Position;
            h.Execute(new RemoveWall(walls[2]));
            Assert.IsNull(h.Layout.SpaceOf(h.Layout.GetRoom(id)), "open");
            Assert.AreEqual(2, h.Layout.OpenEnds().Count);
            h.Execute(new AddWall(from, to, 0.2f, 2.7f));
            Assert.NotNull(h.Layout.SpaceOf(h.Layout.GetRoom(id)), "closed again");
            Assert.AreEqual(1, h.Layout.Rooms.Count);
        }

        [Test]
        public void RoomEditsUndoAndRedo()
        {
            var id = h.Execute(new AddRoom("Kitchen", Inside)).RoomId;
            h.Execute(new RenameRoom(id, "Hall"));
            h.Execute(new MoveRoom(id, new Vector2(1, 3)));
            h.Execute(new SetData(id, "music", "jazz"));
            h.Execute(new RemoveRoom(id));
            Assert.IsEmpty(h.Layout.Rooms);
            h.Undo();
            var room = h.Layout.GetRoom(id);
            Assert.AreEqual("Hall", room.Name);
            Assert.AreEqual(new Vector2(1, 3), room.Position);
            Assert.AreEqual("jazz", room.Data["music"]);
            h.Undo(); h.Undo(); h.Undo();
            Assert.AreEqual("Kitchen", h.Layout.GetRoom(id).Name);
            h.Undo();
            Assert.IsEmpty(h.Layout.Rooms);
            h.Redo(); h.Redo();
            Assert.AreEqual("Hall", h.Layout.GetRoom(id).Name);
        }

        [Test]
        public void MovingARoomFollowsTheSameRules()
        {
            var id = h.Execute(new AddRoom("Kitchen", Inside)).RoomId;
            Refusal(new MoveRoom(id, new Vector2(9, 9)));
            h.Execute(new MoveRoom(id, new Vector2(3, 3)));
            Assert.AreEqual(new Vector2(3, 3), h.Layout.GetRoom(id).Position);
        }

        [Test]
        public void RoomsRoundTripThroughJson()
        {
            var id = h.Execute(new AddRoom("Kitchen", Inside)).RoomId;
            h.Execute(new SetData(id, "music", "jazz"));
            var json = LayoutJson.ToJson(h.Layout);
            StringAssert.Contains($"\"version\": {LayoutJson.Version}", json);
            var room = LayoutJson.FromJson(json).GetRoom(id);
            Assert.AreEqual("Kitchen", room.Name);
            Assert.AreEqual(Inside, room.Position);
            Assert.AreEqual("jazz", room.Data["music"]);
        }

        [Test]
        public void LayoutsWithoutRoomsStillLoad()
        {
            var json = LayoutJson.ToJson(h.Layout).Replace($"\"version\": {LayoutJson.Version}", "\"version\": 3");
            json = System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"rooms\": \\[\\s*\\]", "");
            StringAssert.DoesNotContain("rooms", json);
            var loaded = LayoutJson.FromJson(json);
            Assert.IsEmpty(loaded.Rooms);
            Assert.AreEqual(4, loaded.Walls.Count);
        }

        [Test]
        public void ARoomFileWithATakenNameIsRefused()
        {
            h.Execute(new AddRoom("Kitchen", Inside));
            var json = LayoutJson.ToJson(h.Layout);
            var dup = json.Replace("\"rooms\": [", "\"rooms\": [{\"id\": \"room-99\", \"name\": \"KITCHEN\", \"x\": 9, \"y\": 9, \"data\": []},");
            StringAssert.Contains("already", Assert.Throws<LayoutException>(() => LayoutJson.FromJson(dup)).Message);
        }

        [Test]
        public void RoomCommandsRoundTripThroughJson()
        {
            LayoutCommand[] commands = { new AddRoom("Kitchen", Inside), new RenameRoom("room-9", "Hall"), new MoveRoom("room-9", new Vector2(1, 3)), new RemoveRoom("room-9") };
            var back = LayoutCommandJson.FromJsonList(LayoutCommandJson.ToJson(commands));
            Assert.AreEqual("Kitchen", ((AddRoom)back[0]).Name);
            Assert.AreEqual(Inside, ((AddRoom)back[0]).Position);
            Assert.AreEqual("Hall", ((RenameRoom)back[1]).Name);
            Assert.AreEqual(new Vector2(1, 3), ((MoveRoom)back[2]).Position);
            Assert.AreEqual("room-9", ((RemoveRoom)back[3]).RoomId);
        }
    }
}

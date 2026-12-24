using System;
using System.Collections.Generic;

namespace Seep.Core.Online
{
    /// <summary>
    /// The shape of every message between the app and the server (docs/online.md). Inside the code a message is one flat object;
    /// only this class knows how it looks on the wire:
    /// request  {"id", "action", "correlationId", "data"}
    /// response {"id", "status", "correlationId", "data", "error": {"code", "message"}}
    /// event    {"event", "correlationId", "data"}
    /// </summary>
    public static class Envelope
    {
        public const int Ok = 200;
        public const int ServerError = 500;

        private static readonly Dictionary<string, (int Status, string Message)> Errors = new Dictionary<string, (int, string)>
        {
            ["badRequest"] = (400, "The request is not valid."),
            ["signedOut"] = (401, "Sign in first."),
            ["noCoins"] = (402, "Not enough coins for this table."),
            ["notHost"] = (403, "Only the host can do this."),
            ["botLimit"] = (403, "Bots are not allowed at this table."),
            ["noRoom"] = (404, "There is no such room."),
            ["noLogin"] = (404, "This login is not available."),
            ["loginExpired"] = (410, "The login code is no longer valid."),
            ["update"] = (426, "This version of the app is too old."),
            ["tooMany"] = (429, "Too many requests. Try again later."),
            ["serverError"] = (ServerError, "Something went wrong on the server."),
            ["offline"] = (503, "The server cannot be reached."),
            ["alreadyClaimed"] = (409, "Already claimed today."),
            ["enoughCoins"] = (409, "The balance is not low enough."),
            ["notYet"] = (409, "Not available yet."),
            ["repeated"] = (409, "This was already done."),
            ["inRoom"] = (409, "Leave the current room first."),
            ["roomFull"] = (409, "The room is full."),
            ["started"] = (409, "The game has already started."),
            ["seatTaken"] = (409, "The seat is taken."),
            ["notFull"] = (409, "Some seats are still free."),
            ["notReady"] = (409, "Not everybody is ready."),
            ["stale"] = (409, "The game has moved on."),
            ["loginTaken"] = (409, "This login belongs to another account."),
        };

        /// <summary>A refused card move has a code of its own and is always 422.</summary>
        public static int StatusOf(string code) => Errors.TryGetValue(code, out (int Status, string Message) e) ? e.Status : 422;

        public static string NewCorrelationId() => Guid.NewGuid().ToString("N").Substring(0, 8);

        public static JsonObject Request(long id, string correlationId, JsonObject flat) =>
            new JsonObject { ["id"] = id, ["action"] = flat.Text("do"), ["correlationId"] = correlationId, ["data"] = flat.Without("do") };

        public static JsonObject Response(long id, string correlationId, JsonObject data, string error = null) => new JsonObject
        {
            ["id"] = id,
            ["status"] = error == null ? Ok : StatusOf(error),
            ["correlationId"] = correlationId,
            ["data"] = data,
            ["error"] = error == null ? null : new JsonObject { ["code"] = error, ["message"] = Errors.TryGetValue(error, out (int Status, string Message) e) ? e.Message : "The move is against the rules." },
        };

        public static JsonObject Event(string correlationId, JsonObject flat) =>
            new JsonObject { ["event"] = flat.Text("push"), ["correlationId"] = correlationId, ["data"] = flat.Without("push") };

        /// <summary>
        /// A received message as a flat object: the fields of "data", with "do" for a request, "push" for an event, and "re", "ok"
        /// and "error" for a response.
        /// </summary>
        public static JsonObject Open(JsonObject wire)
        {
            JsonObject flat = (wire.Object("data") ?? new JsonObject()).Without("do", "push", "re", "ok", "error");
            if (wire.Has("action")) flat["do"] = wire.Text("action");
            if (wire.Has("event")) flat["push"] = wire.Text("event");
            if (!wire.Has("status")) return flat;
            flat["re"] = wire.Number("id");
            flat["ok"] = wire.Int("status") == Ok;
            if (wire.Has("error")) flat["error"] = wire.Object("error").Text("code");
            return flat;
        }
    }
}

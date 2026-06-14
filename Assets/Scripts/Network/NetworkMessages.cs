using System;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalFormation.Network
{
    [Serializable]
    public class NetMessage
    {
        public string type;
        public string roomCode;
        public string data;
    }

    [Serializable] public class RoomCreated { public string roomCode; }
    [Serializable] public class RoomJoined { public string roomCode; public int playerNumber; }
    [Serializable] public class GameStart { public int yourPlayer; }
    [Serializable] public class CreateRoomMsg { public bool isPublic; public string roomName; public string playerId; }
    [Serializable] public class ErrorMessageMsg { public string message; }

    [Serializable]
    public class UnitPlacedMsg
    {
        public string unitId;
        public string unitClass;
        public int tileQ;
        public int tileR;
    }

    [Serializable]
    public class UnitMovedMsg
    {
        public string unitId;
        public int fromQ; public int fromR;
        public int toQ; public int toR;
    }

    [Serializable]
    public class TargetResult
    {
        public string targetId;
        public int damage; // negative for healing
        public bool isBlocked;
    }

    [Serializable]
    public class UnitAttackedMsg
    {
        public string attackerId;
        public string defenderId;
        public bool useAbility;
        public List<TargetResult> targets = new List<TargetResult>();
    }

    [Serializable]
    public class TurnEndedMsg
    {
        public int turnNumber;
    }

    [Serializable]
    public class ChatMsg
    {
        public string sender;
        public string message;
    }

    [Serializable]
    public class RoomInfo
    {
        public string roomCode;
        public string roomName;
        public int latency;
        public string createdAt;
        public bool isPublic;
    }

    [Serializable]
    public class RoomListResponse
    {
        public List<RoomInfo> rooms;
    }

    /// <summary>
    /// Helper to serialize/deserialize network messages.
    /// </summary>
    public static class NetSerializer
    {
        public static string Serialize(string type, object data)
        {
            var msg = new NetMessage
            {
                type = type,
                data = JsonUtility.ToJson(data)
            };
            return JsonUtility.ToJson(msg);
        }

        public static NetMessage Deserialize(string json)
        {
            return JsonUtility.FromJson<NetMessage>(json);
        }

        public static T DeserializeData<T>(NetMessage msg)
        {
            return JsonUtility.FromJson<T>(msg.data);
        }
    }
}

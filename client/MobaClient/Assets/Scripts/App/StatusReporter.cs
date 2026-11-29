using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Moba.Client.App
{
    /// <summary>
    /// Trạng thái ứng dụng gửi ra trang web cho smoke test. JsonUtility cần field public đúng tên khóa JSON.
    /// </summary>
    [Serializable]
    public sealed class AppStatus
    {
        public string screen;
        public string userName;
        public bool connected;
        public long roundTripMs;
        public string roomCode;
        public string roomState;
        public string roomMode;
        public bool roomHasPassword;
        public int roomPlayers;
        public int openRoomCount;
        public List<string> roomChampions = new List<string>();
        public string lastChat;
        public string lastError;
        public int myUnitId;
        public float myX;
        public float myHealth;
        public float enemyHealth;
        public string matchResult;
        public int myLevel;
        public int myGold;
        public int myCreepScore;
        public int visibleMinions;
        public float myEnergy;
        public int myQRank;
        public float myQCooldown;
        public int myFirstItem;
        public bool myCanShop;
        public int profileWins = -1;
        public int profileLosses = -1;
        public int soundsPlayed;
        public string lastSound;
        public float lastSoundVolume;
        public float volumeMaster;
        public float volumeEffects;
        public float volumeVoice;
    }

    /// <summary>
    /// Đẩy <see cref="AppStatus"/> ra window.__moba (qua MobaStatus.jslib) mỗi khi có thay đổi.
    /// Trong editor thì không làm gì.
    /// </summary>
    public static class StatusReporter
    {
        private static string lastJson;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void MobaReport(string json);
#endif

        public static void Publish(AppStatus status)
        {
            string json = JsonUtility.ToJson(status);
            if (json == lastJson)
            {
                return;
            }
            lastJson = json;

#if UNITY_WEBGL && !UNITY_EDITOR
            MobaReport(json);
#endif
        }
    }
}

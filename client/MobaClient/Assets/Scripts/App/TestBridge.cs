using System;
using Moba.Client.Net;
using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.App
{
    /// <summary>
    /// Cầu nối cho smoke test: trang web gọi unityInstance.SendMessage("MobaApp", "TestXxx", json) để làm đúng
    /// những thao tác người chơi làm bằng chuột. Chỉ được gắn khi trang mở với ?test=1 và không có quyền gì
    /// hơn người chơi bình thường.
    /// </summary>
    public sealed class TestBridge : MonoBehaviour
    {
        [Serializable]
        private sealed class Credentials
        {
            public string userName;
            public string password;
            public string inviteCode;
        }

        private MobaApp app;

        private void Awake()
        {
            app = GetComponent<MobaApp>();
        }

        public void TestRegister(string json)
        {
            Credentials credentials = JsonUtility.FromJson<Credentials>(json);
            app.Register(credentials.userName, credentials.password, credentials.inviteCode);
        }

        public void TestLogin(string json)
        {
            Credentials credentials = JsonUtility.FromJson<Credentials>(json);
            app.Login(credentials.userName, credentials.password);
        }

        public void TestCreateRoom(string json)
        {
            app.CreateRoom(JsonUtility.FromJson<CreateRoomBody>(json));
        }

        public void TestCreateSoloRoom(string json)
        {
            CreateSoloRoomBody body = JsonUtility.FromJson<CreateSoloRoomBody>(json);
            app.CreateSoloRoom(body.mode, body.botChampion);
        }

        public void TestPracticeCommand(string kindName)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            if (Enum.TryParse(kindName, true, out CommandKind kind))
            {
                app.CurrentMatch.CommandSimple(kind);
            }
        }

        public void TestJoinRoom(string code)
        {
            app.JoinRoom(code, null);
        }

        [Serializable]
        private sealed class JoinPasswordRequest
        {
            public string code;
            public string password;
            public string roomName;
        }

        public void TestOpenRoomsTab(string unused)
        {
            app.OpenRoomsTab();
        }

        public void TestSetCreateDraft(string json)
        {
            CreateRoomBody body = JsonUtility.FromJson<CreateRoomBody>(json);
            app.SetCreateRoomDraft(body.name, body.mode, body.password, body.fillBots);
        }

        public void TestOpenPasswordPrompt(string json)
        {
            JoinPasswordRequest req = JsonUtility.FromJson<JoinPasswordRequest>(json);
            app.OpenPasswordPrompt(req.code, string.IsNullOrEmpty(req.roomName) ? req.code : req.roomName);
        }

        public void TestSubmitPasswordPrompt(string password)
        {
            app.SubmitPasswordPrompt(password);
        }

        public void TestJoinRoomWithPassword(string json)
        {
            JoinPasswordRequest req = JsonUtility.FromJson<JoinPasswordRequest>(json);
            app.JoinRoom(req.code, req.password);
        }

        public void TestAddBot(string mode)
        {
            app.AddBot(mode == "all" || mode == "true");
        }

        public void TestSwitchTeam(string team)
        {
            app.SwitchTeam(team);
        }

        public void TestHostStartMatch(string fillBots)
        {
            app.HostStartMatch(fillBots == "true" || fillBots == "1");
        }

        public void TestPick(string champion)
        {
            app.Pick(champion);
        }

        public void TestToggleRunes(string unused)
        {
            app.ToggleRunes();
        }

        /// <summary>Mở ô nhập của chat tổng trong trận như khi bấm Enter; tham số "close" thì đóng như khi bấm Esc.</summary>
        public void TestOpenChat(string mode)
        {
            if (mode == "close")
            {
                app.CloseMatchChat();
                return;
            }
            app.OpenMatchChat();
        }

        [Serializable]
        private sealed class VolumeRequest
        {
            public bool open;
            public float master;
            public float effects;
            public float voice;
        }

        /// <summary>Mở hoặc đóng bảng âm lượng và đặt ba mức, ví dụ {"open":true,"master":0.6,"effects":1,"voice":0.4}.</summary>
        public void TestVolume(string json)
        {
            VolumeRequest request = JsonUtility.FromJson<VolumeRequest>(json);
            app.ShowVolumePanel(request.open, request.master, request.effects, request.voice);
        }

        [Serializable]
        private sealed class OptionsRequest
        {
            public bool open;
            public string tab;
        }

        /// <summary>Mở hoặc đóng Menu Tùy Chọn chuẩn LMHT gốc và chuyển tab ("hotkeys", "sound", "video", "interface", "game").</summary>
        public void TestOptions(string json)
        {
            OptionsRequest request = JsonUtility.FromJson<OptionsRequest>(json);
            app.ShowOptionsMenu(request.open, request.tab);
        }

        /// <summary>Hiện hộp mô tả của một ô trên thanh kỹ năng (Q, W, E, R, P, D, F, M hoặc 1 đến 6); khóa khác thì ẩn.</summary>
        public void TestShowTooltip(string key)
        {
            app.ShowHudTooltip(key);
        }

        /// <summary>Bật/tắt vòng tầm chiêu 3D trên mặt đất cho chiêu Q/W/E/R (chuỗi rỗng để tắt).</summary>
        public void TestPreviewRange(string key)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.PreviewRange(key);
            }
        }

        public void TestShowLoading(string visible)
        {
            app.ShowLoadingPreview(visible == "true");
        }

        public void TestShowVictory(string mode)
        {
            if (mode == "hide" || string.IsNullOrEmpty(mode))
            {
                app.ShowVictoryPreview(false, true, string.Empty);
                return;
            }
            bool won = mode != "defeat";
            app.ShowVictoryPreview(true, won, won ? "Phá hủy Nhà Chính Nexus" : "Nhà Chính phe bạn đã bị phá hủy");
        }

        /// <summary>Lưu trang ngọc mặc định của một hệ (mã hệ, ví dụ 8100).</summary>
        public void TestSetRunes(string treeId)
        {
            app.SetRunes(RuneCatalog.DefaultPage(int.Parse(treeId)));
        }

        public void TestReady(string ready)
        {
            app.SetReady(ready == "true");
        }

        public void TestRoomChat(string text)
        {
            app.SendRoomChat(text);
        }

        public void TestOpenProfile(string unused)
        {
            app.OpenProfile();
        }

        public void TestLeaveRoom(string unused)
        {
            app.LeaveRoom();
        }

        [Serializable]
        private sealed class Point
        {
            public float x;
            public float y;
        }

        /// <summary>
        /// Đi tới một điểm theo tọa độ luật chơi, ví dụ {"x":3200,"y":0}.
        /// </summary>
        public void TestMove(string json)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            Point point = JsonUtility.FromJson<Point>(json);
            app.CurrentMatch.CommandMove(point.x, point.y);
        }

        /// <summary>
        /// Đánh tướng đối phương, giống chuột phải vào đối thủ.
        /// </summary>
        public void TestAttackEnemy(string unused)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            int enemyId = app.CurrentMatch.FindEnemyChampionId();
            if (enemyId != 0)
            {
                app.CurrentMatch.CommandAttack(enemyId);
            }
        }

        /// <summary>
        /// Dựng sẵn các hiệu ứng pixel art lấy từ tranh mẫu (vòng xoáy quanh chân, đạn trăng khuyết) quanh tướng của mình
        /// và giữ vài giây, để chụp ảnh kiểm tra mà không phải canh thời điểm.
        /// </summary>
        public void TestShowEffects(string unused)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.ShowEffectsDemo();
            }
        }

        /// <summary>
        /// Đánh lính đối phương gần nhất, giống chuột phải vào lính.
        /// </summary>
        public void TestAttackNearestMinion(string unused)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            int minionId = app.CurrentMatch.FindNearestEnemyMinionId();
            if (minionId != 0)
            {
                app.CurrentMatch.CommandAttack(minionId);
            }
        }

        /// <summary>Mua món theo mã, ví dụ "2".</summary>
        public void TestBuy(string itemId)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandBuy(byte.Parse(itemId));
            }
        }

        /// <summary>Bán món ở ô, ví dụ "0".</summary>
        public void TestSell(string slot)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandSell(int.Parse(slot));
            }
        }

        /// <summary>Hoàn tác giao dịch mua/bán gần nhất tại bệ đá.</summary>
        public void TestUndoShop(string unused)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandUndoShop();
            }
        }

        /// <summary>Kích hoạt trang bị ở ô (0-5) kèm điểm nhắm tùy chọn.</summary>
        public void TestUseItem(string slot)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandUseItem(int.Parse(slot));
            }
        }

        [Serializable]
        private sealed class PingRequest
        {
            public float x;
            public float y;
            public int kind;
        }

        /// <summary>Gửi Ping chiến thuật tới điểm (x, y) với kind (1..4).</summary>
        public void TestPing(string json)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            PingRequest req = JsonUtility.FromJson<PingRequest>(json);
            app.CurrentMatch.CommandPing(new Vector2(req.x, req.y), req.kind > 0 ? req.kind : 1);
        }

        /// <summary>Cắm Mắt Xanh (Trinket Ward) tới tọa độ luật chơi {"x":7200,"y":415}.</summary>
        public void TestPlaceWard(string json)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            Point point = JsonUtility.FromJson<Point>(json);
            app.CurrentMatch.CommandPlaceWard(new Vector2(point.x, point.y));
        }

        [Serializable]
        private sealed class CameraPanRequest
        {
            public float rx;
            public float rz;
            public float dist;
            public bool clear;
        }

        /// <summary>Di chuyển camera tự do tới tọa độ Riot Map11 (rx, rz) với khoảng cách dist (m), hoặc clear=true để quay lại theo tướng.</summary>
        public void TestPanCamera(string json)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            CameraPanRequest req = JsonUtility.FromJson<CameraPanRequest>(json);
            if (req.clear)
            {
                app.CurrentMatch.SetCameraOverride(false, Vector3.zero, -1f);
                return;
            }
            Vector3 world = Moba.Client.Match.PixelMap.RiotToWorld(req.rx, req.rz);
            world.y = Moba.Client.Match.MidLaneProps3D.SampleGroundY(world.x, world.z);
            app.CurrentMatch.SetCameraOverride(true, world, req.dist);
        }

        /// <summary>Nâng chiêu: "Q", "W", "E" hoặc "R".</summary>
        public void TestLevelUp(string slotName)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandLevelUp(ParseSlot(slotName));
            }
        }

        /// <summary>
        /// Dùng chiêu nhắm vào vị trí hiện tại của tướng đối phương, ví dụ "Q".
        /// R và Thiêu Đốt cần mục tiêu nên tự chọn tướng đối phương.
        /// </summary>
        public void TestCastAtEnemy(string slotName)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            int enemyId = app.CurrentMatch.FindEnemyChampionId();
            Vector2 enemyPosition = Vector2.zero;
            if (app.CurrentMatch.LatestSnapshot != null)
            {
                foreach (Moba.Protocol.UnitSnapshot unit in app.CurrentMatch.LatestSnapshot.Units)
                {
                    if (unit.Id == enemyId)
                    {
                        enemyPosition = new Vector2(unit.X, unit.Y);
                    }
                }
            }
            app.CurrentMatch.CommandAbility(ParseSlot(slotName), enemyPosition, enemyId);
        }

        /// <summary>Tốc Biến tới điểm, ví dụ {"x":3200,"y":0}.</summary>
        public void TestFlash(string json)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            Point point = JsonUtility.FromJson<Point>(json);
            app.CurrentMatch.CommandAtPoint(Moba.Simulation.CommandKind.Flash, new Vector2(point.x, point.y), 0);
        }

        /// <summary>Thiêu Đốt tướng đối phương, như bấm F khi trỏ chuột vào đối thủ.</summary>
        public void TestIgnite(string unused)
        {
            if (app.CurrentMatch == null)
            {
                return;
            }
            int enemyId = app.CurrentMatch.FindEnemyChampionId();
            if (enemyId != 0)
            {
                app.CurrentMatch.CommandAtPoint(Moba.Simulation.CommandKind.Ignite, Vector2.zero, enemyId);
            }
        }

        /// <summary>
        /// Dựng sẵn hiệu ứng từng chiêu của tướng mình cùng Tường Gió, lốc xoáy, phân thân hoặc phi tiêu để chụp ảnh kiểm tra. Tham số "giây" (bỏ trống thì 12) lần lượt
        /// mọi chiêu; "giây,số" chỉ lặp riêng chiêu thứ số (tính từ 0) của trình tự.
        /// </summary>
        public void TestShowChampion(string argument)
        {
            float duration = 12f;
            int onlyStep = -1;
            if (!string.IsNullOrEmpty(argument))
            {
                string[] parts = argument.Split(',');
                float parsedSeconds;
                if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsedSeconds) && parsedSeconds > 0f)
                {
                    duration = parsedSeconds;
                }
                int parsedStep;
                if (parts.Length > 1 && int.TryParse(parts[1], out parsedStep) && parsedStep >= 0)
                {
                    onlyStep = parsedStep;
                }
            }
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.ShowChampionDemo(duration, onlyStep);
            }
        }

        /// <summary>
        /// Giữ mọi tướng trong cảnh ở tư thế đánh hoặc dùng chiêu để chụp ảnh kiểm tra khung hình và chiều lật gương; tham số "attack,giây" hoặc "cast,giây"
        /// (bỏ trống thì đánh trong 30 giây).
        /// </summary>
        public void TestHoldPose(string argument)
        {
            bool cast = false;
            float duration = 30f;
            if (!string.IsNullOrEmpty(argument))
            {
                string[] parts = argument.Split(',');
                cast = parts[0] == "cast";
                float parsedSeconds;
                if (parts.Length > 1 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsedSeconds) && parsedSeconds > 0f)
                {
                    duration = parsedSeconds;
                }
            }
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.HoldChampionPoses(cast, duration);
            }
        }

        /// <summary>Dựng sẵn hiệu ứng Hồi Máu lặp lại quanh tướng của mình để chụp ảnh kiểm tra; tham số là số giây giữ (bỏ trống thì 8).</summary>
        public void TestShowHeal(string seconds)
        {
            float duration;
            if (!float.TryParse(seconds, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out duration) || duration <= 0f)
            {
                duration = 8f;
            }
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.ShowHealDemo(duration);
            }
        }

        /// <summary>Dùng Hồi Máu như bấm phím của ô đang mang phép này (chỉ có tác dụng nếu tướng mình đã chọn Hồi Máu ở phòng chờ).</summary>
        public void TestHeal(string unused)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandSimple(Moba.Simulation.CommandKind.Heal);
            }
        }

        [Serializable]
        private sealed class SpellsRequest
        {
            public string spellD;
            public string spellF;
        }

        /// <summary>Chọn phép bổ trợ ở phòng chờ, ví dụ {"spellD":"HEAL","spellF":"FLASH"}.</summary>
        public void TestSpells(string json)
        {
            SpellsRequest request = JsonUtility.FromJson<SpellsRequest>(json);
            app.SetSpells(Moba.Simulation.SummonerKit.FromApiName(request.spellD), Moba.Simulation.SummonerKit.FromApiName(request.spellF));
        }

        /// <summary>
        /// Dựng sẵn hiệu ứng phép bổ trợ lặp lại (Tốc Biến, quả cầu lửa, lửa bám thân) để chụp ảnh kiểm tra; tham số là số giây giữ (bỏ trống thì 8).
        /// </summary>
        public void TestShowSpellEffects(string seconds)
        {
            float duration;
            if (!float.TryParse(seconds, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out duration) || duration <= 0f)
            {
                duration = 8f;
            }
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.ShowSpellDemo(duration);
            }
        }

        private static Moba.Simulation.AbilitySlot ParseSlot(string slotName)
        {
            if (slotName == "W")
            {
                return Moba.Simulation.AbilitySlot.W;
            }
            if (slotName == "E")
            {
                return Moba.Simulation.AbilitySlot.E;
            }
            if (slotName == "R")
            {
                return Moba.Simulation.AbilitySlot.R;
            }
            return Moba.Simulation.AbilitySlot.Q;
        }

        public void TestRecall(string unused)
        {
            if (app.CurrentMatch != null)
            {
                app.CurrentMatch.CommandSimple(Moba.Simulation.CommandKind.Recall);
            }
        }
    }
}

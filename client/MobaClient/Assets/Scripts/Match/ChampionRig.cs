using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Hình tướng là sprite pixel art (xem <see cref="PixelSprites.Champion"/>): tướng có tờ khung 3D nhiều hướng (kết xuất từ mô hình trong Blender)
    /// thì đổi hướng theo hướng nhìn và đổi khung theo trạng thái; các tướng còn lại dùng tranh pixel một hướng (có bản lật gương cho đánh và dùng
    /// chiêu) hoặc võ tăng tự vẽ. Hoạt ảnh bằng cách đổi khung: đứng (vòng lặp nhiều khung), đi theo quãng đường, tư thế đánh, tư thế dùng chiêu.
    /// </summary>
    public sealed class ChampionRig : MonoBehaviour
    {
        private const float AttackDuration = 0.22f;
        private const float CastDuration = 0.26f;

        /// <summary>Quãng đường (mét) cho một chu kỳ đi đủ hai bước của mô hình 3D; khớp tốc độ hoạt ảnh với tốc độ chạy để chân không trượt.</summary>
        private const float StrideMeters = 3.2f;

        private PixelBody pixel;
        private ChampionLook look;
        private float walkPhase;
        private float idlePhase;
        private float attackTimer;
        private float castTimer;
        private bool q3ReadyActive;

        /// <summary>True when Yasuo Gathering Storm (Q3) body wind aura is active.</summary>
        public bool IsQ3ReadyActive
        {
            get { return q3ReadyActive; }
        }

        /// <summary>Updates Q3 ready state for body wind aura sync.</summary>
        public void SetQ3ReadyState(bool active)
        {
            q3ReadyActive = active;
        }

        public static ChampionRig Build(Transform parent, Team team, ChampionId champion)
        {
            GameObject root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            ChampionRig rig = root.AddComponent<ChampionRig>();
            rig.look = PixelSprites.Champion(champion, team);
            int pivot = 0;
            if (rig.look.Sheet != null)
            {
                pivot = rig.look.Sheet.Pivot;
            }
            rig.pixel = PixelBody.Create(root.transform, "Pixel", rig.look.Frames, pivot);
            return rig;
        }

        public float HeightMeters
        {
            get { return pixel.HeightMeters; }
        }

        /// <summary>Thân sprite, để lấy khung hình hiện tại làm ảnh dư khi lướt.</summary>
        public PixelBody Body
        {
            get { return pixel; }
        }

        /// <summary>Gọi khi tướng bắt đầu một đòn đánh.</summary>
        public void PlayAttack()
        {
            attackTimer = AttackDuration;
            castTimer = 0f;
        }

        /// <summary>Gọi khi tướng dùng chiêu.</summary>
        public void PlayCast()
        {
            castTimer = CastDuration;
        }

        /// <summary>Chỉ để kiểm thử ngầm: giữ tư thế đánh hoặc dùng chiêu vài giây để chụp ảnh khung hình và chiều lật gương của tranh gốc.</summary>
        public void HoldPose(bool cast, float seconds)
        {
            if (cast)
            {
                castTimer = seconds;
                attackTimer = 0f;
            }
            else
            {
                attackTimer = seconds;
                castTimer = 0f;
            }
        }

        /// <summary>
        /// Chọn khung hình mỗi khung theo tốc độ di chuyển hiển thị (mét mỗi giây): đòn đánh và chiêu ưu tiên hơn chạy, chạy hơn đứng.
        /// direction là chỉ số hướng nhìn theo màn hình (xem <see cref="PixelView.DirectionIndex"/>), chỉ dùng với tờ khung nhiều hướng.
        /// </summary>
        public void Animate(float speed, float deltaTime, bool facingRight, int direction)
        {
            if (look.Sheet != null)
            {
                AnimateSheet(speed, deltaTime, direction);
                return;
            }

            // Tranh gốc của khung đánh và dùng chiêu quay về một phía; quay mặt ngược lại thì dùng bản lật gương nếu có.
            bool mirrored = facingRight != look.ArtFacesRight;
            if (attackTimer > 0f)
            {
                attackTimer -= deltaTime;
                if (mirrored && look.AttackMirror >= 0)
                {
                    pixel.SetFrame(look.AttackMirror);
                }
                else
                {
                    pixel.SetFrame(look.Attack);
                }
                return;
            }
            if (castTimer > 0f)
            {
                castTimer -= deltaTime;
                if (mirrored && look.CastMirror >= 0)
                {
                    pixel.SetFrame(look.CastMirror);
                }
                else
                {
                    pixel.SetFrame(look.Cast);
                }
                return;
            }

            if (speed > 0.3f)
            {
                walkPhase += deltaTime * Mathf.Clamp(speed, 1f, 6f) * 1.6f;
                pixel.SetFrame(look.WalkStart + Mathf.FloorToInt(walkPhase) % look.WalkCount);
                return;
            }

            idlePhase += deltaTime * look.IdleFps;
            pixel.SetFrame(look.IdleStart + Mathf.FloorToInt(idlePhase) % look.IdleCount);
        }

        /// <summary>Tờ khung nhiều hướng: hàng của hướng hiện tại, cột theo trạng thái (đứng, đi, đánh, dùng chiêu).</summary>
        private void AnimateSheet(float speed, float deltaTime, int direction)
        {
            DirectionalSheet sheet = look.Sheet;
            Texture2D[] row = sheet.Frames[Mathf.Clamp(direction, 0, sheet.Directions - 1)];

            if (attackTimer > 0f)
            {
                attackTimer -= deltaTime;
                float progress = 1f - Mathf.Clamp01(attackTimer / AttackDuration);
                int index = Mathf.Min(sheet.AttackCount - 1, Mathf.FloorToInt(progress * sheet.AttackCount));
                pixel.SetTexture(row[sheet.AttackStart + index]);
                return;
            }
            if (castTimer > 0f)
            {
                castTimer -= deltaTime;
                float progress = 1f - Mathf.Clamp01(castTimer / CastDuration);
                int index = Mathf.Min(sheet.CastCount - 1, Mathf.FloorToInt(progress * sheet.CastCount));
                pixel.SetTexture(row[sheet.CastStart + index]);
                return;
            }

            if (speed > 0.3f)
            {
                // Quãng đường đi được quyết định khung đi, nên chân khớp tốc độ chạy thật.
                walkPhase += deltaTime * speed / StrideMeters;
                walkPhase -= Mathf.Floor(walkPhase);
                int index = Mathf.Min(sheet.WalkCount - 1, Mathf.FloorToInt(walkPhase * sheet.WalkCount));
                pixel.SetTexture(row[sheet.WalkStart + index]);
                return;
            }

            idlePhase += deltaTime * look.IdleFps;
            int idle = Mathf.FloorToInt(idlePhase) % sheet.IdleCount;
            pixel.SetTexture(row[idle]);
        }
    }
}

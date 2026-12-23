using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Phantom Mirage decoy ball spawned by Boss #2 (The Prism) or Player's Prism paddle.
    /// Flies along a plausible mirrored arc and shatters harmlessly on contact or expiry.
    /// </summary>
    public class DecoyBall : MonoBehaviour
    {
        private Vector3 velocity;
        private float gravity = 11.5f;
        private float lifeTimer;
        private bool active;

        public void Launch(Vector3 startPos, Vector3 initialVelocity, Color tint)
        {
            transform.position = startPos;
            velocity = initialVelocity;
            lifeTimer = 2.2f;
            active = true;
            gameObject.SetActive(true);

            var rend = GetComponent<Renderer>();
            if (rend != null)
            {
                var block = new MaterialPropertyBlock();
                rend.GetPropertyBlock(block);
                block.SetColor("_BaseColor", tint);
                block.SetColor("_EmissionColor", Palette.Emissive(tint, 1.25f));
                rend.SetPropertyBlock(block);
            }
        }

        public void Shatter()
        {
            if (!active) return;
            active = false;
            if (VfxManager.Instance != null)
                VfxManager.Instance.EmitBurst(transform.position, Palette.PrismCyan, 10, 1.1f, 0.85f);
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!active) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                return;

            float dt = Time.deltaTime;
            lifeTimer -= dt;
            if (lifeTimer <= 0f)
            {
                Shatter();
                return;
            }

            velocity.y -= gravity * dt;
            Vector3 pos = transform.position + velocity * dt;

            // Bounce on table surface
            if (pos.y <= BallController.TableSurfaceY + BallController.BallRadius &&
                velocity.y < 0f &&
                Mathf.Abs(pos.x) <= BallController.TableHalfWidth &&
                Mathf.Abs(pos.z) <= BallController.TableHalfLength)
            {
                pos.y = BallController.TableSurfaceY + BallController.BallRadius;
                velocity.y = Mathf.Clamp(Mathf.Abs(velocity.y) * 0.72f, 3.6f, 5.2f);
            }

            transform.position = pos;

            // Shatter once past either baseline
            if (Mathf.Abs(pos.z) > BallController.TableHalfLength + 1.1f || pos.y < 0.25f)
            {
                Shatter();
            }
        }
    }
}

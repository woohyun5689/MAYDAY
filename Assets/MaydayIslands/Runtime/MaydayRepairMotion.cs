using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mayday
{
    // Apply the arm pose after the Animator and player camera, before the delivered DQ skin.
    [DefaultExecutionOrder(200)]
    public sealed class MaydayRepairMotion : MonoBehaviour
    {
        const float CycleSeconds = .78f;
        const float ContactPhase = .60f;
        // The face, rather than the grip or centre of the hammer head, touches the mesh.
        static readonly Vector3 HammerFace = new(0, .30f, .155f);
        MaydaySession session;
        Tools firstPerson;
        AudioSource impacts;
        AudioClip impactClip;
        readonly Dictionary<int, RepairPose> poses = new();
        readonly List<int> removed = new();

        sealed class RepairPose
        {
            public int system = -1;
            public float time, reported;
            public int lastImpact = -1;
            public GameObject view;
            public MaydayActor actorRig;
            public Arm right, left;
            public Tools tools;
        }

        sealed class Arm
        {
            public Transform upper, forearm, hand;
            Quaternion upperRotation, forearmRotation, handRotation;
            Vector3 forearmPosition, handPosition;
            bool posed;

            public void Restore()
            {
                if (!posed) return;
                if (upper) upper.localRotation = upperRotation;
                if (forearm) { forearm.localRotation = forearmRotation; forearm.localPosition = forearmPosition; }
                if (hand) { hand.localRotation = handRotation; hand.localPosition = handPosition; }
                posed = false;
            }

            public void Pose(Vector3 target, Vector3 pole, Quaternion gripRotation)
            {
                if (!upper || !forearm || !hand) return;
                upperRotation = upper.localRotation;
                forearmRotation = forearm.localRotation;
                handRotation = hand.localRotation;
                forearmPosition = forearm.localPosition;
                handPosition = hand.localPosition;
                posed = true;
                Vector3 shoulder = upper.position;
                float upperLength = Vector3.Distance(shoulder, forearm.position);
                float lowerLength = Vector3.Distance(forearm.position, hand.position);
                if (upperLength < .001f || lowerLength < .001f) return;
                Vector3 direction = target - shoulder;
                // Retarget the stylized crew's short arms to the world-space work
                // pose. Clamping the wrist alone leaves the held hammer floating
                // beyond the hand. Restore these offsets before the next Animator
                // evaluation and when the job ends, so other actions keep their rig.
                float reach = Mathf.Max(1, (direction.magnitude + .015f) / (upperLength + lowerLength));
                forearm.localPosition = forearmPosition * reach;
                hand.localPosition = handPosition * reach;
                upperLength *= reach; lowerLength *= reach;
                float distance = Mathf.Clamp(direction.magnitude,
                    Mathf.Abs(upperLength - lowerLength) + .001f, upperLength + lowerLength - .001f);
                direction = direction.sqrMagnitude > .000001f ? direction.normalized : Vector3.forward;
                Vector3 bend = Vector3.ProjectOnPlane(pole - shoulder, direction).normalized;
                if (bend.sqrMagnitude < .001f) bend = Vector3.Cross(direction, Vector3.up).normalized;
                float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2 * distance);
                float height = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
                Vector3 elbow = shoulder + direction * along + bend * height;
                upper.rotation = Quaternion.FromToRotation(forearm.position - shoulder, elbow - shoulder) * upper.rotation;
                Vector3 wrist = shoulder + direction * distance;
                forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position, wrist - forearm.position) * forearm.rotation;
                hand.rotation = gripRotation;
            }
        }

        sealed class Tools
        {
            public Transform root, hammer, leftHand, rightSleeve, leftSleeve, rightUpperSleeve, leftUpperSleeve;
            public Transform[] sparks;
        }

        public void Initialize(MaydaySession owner)
        {
            session = owner;
            var sound = new GameObject("Repair hammer sound");
            sound.transform.SetParent(transform, false);
            impacts = sound.AddComponent<AudioSource>();
            impacts.playOnAwake = false;
            impacts.spatialBlend = 0;
            impacts.volume = .22f;
            impactClip = MakeImpactClip();
        }

        // Restore before the next Animator evaluation, including culled/inactive character rigs.
        void Update()
        {
            foreach (var pose in poses.Values) { pose.right?.Restore(); pose.left?.Restore(); }
        }

        void LateUpdate()
        {
            if (session == null || session.player == null || session.player.view == null) return;
            bool usable = session.Started && !session.State.aircraft.failed && !session.State.aircraft.won;
            bool overlay = session.MenuOpen || session.MapOpen || session.HelpOpen || session.CraftingOpen;
            bool paused = session.Solo && session.MenuOpen;
            bool showHands = false;
            foreach (var actor in session.State.actors)
            {
                if (!poses.TryGetValue(actor.id, out var pose))
                {
                    pose = new RepairPose();
                    poses.Add(actor.id, pose);
                }
                Vector3 contact = default, normal = default;
                bool active = usable && session.IsRepairing(actor) &&
                    session.TryGetRepairContact(actor, out contact, out normal);
                if (!active)
                {
                    pose.system = -1;
                    pose.lastImpact = -1;
                    if (pose.tools != null) pose.tools.root.gameObject.SetActive(false);
                    if (usable) PresentSingleHandCarry(actor, pose);
                    continue;
                }
                float reported = session.RepairProgress(actor.repairingSystem) * MaydaySession.KitRepairDuration(actor.repairingSystem);
                if (pose.system != actor.repairingSystem || reported < pose.reported - .2f)
                {
                    pose.system = actor.repairingSystem;
                    pose.time = reported;
                    pose.lastImpact = Mathf.FloorToInt(pose.time / CycleSeconds - ContactPhase);
                }
                else if (!paused)
                {
                    pose.time = Mathf.Min(pose.time + Time.deltaTime, reported + .10f);
                    if (reported != pose.reported) pose.time += Mathf.Clamp(reported - pose.time, -.012f, .04f);
                }
                pose.reported = reported;
                float phase = Mathf.Repeat(pose.time / CycleSeconds, 1);
                float enter = Mathf.SmoothStep(0, 1, Mathf.Clamp01(pose.time / .18f));
                bool local = actor.id == session.LocalActorId;
                bool chase = session.player.ChaseCamera && (!actor.cabin || session.State.aircraft.pilot == actor.id);
                Quaternion body = (actor.cabin ? session.aircraft.transform.rotation : Quaternion.identity) *
                    Quaternion.Euler(0, actor.yaw, 0);
                Vector3 feet = session.ActorWorld(actor);
                if (local && !chase && !overlay)
                {
                    if (firstPerson == null) firstPerson = BuildTools(true);
                    firstPerson.root.gameObject.SetActive(true);
                    AnimateTools(firstPerson, phase, enter, contact, normal, feet, body);
                    PresentSleeves(firstPerson, feet, body);
                    showHands = true;
                }
                int hit = Mathf.FloorToInt(pose.time / CycleSeconds - ContactPhase);
                if (local && hit > pose.lastImpact && !overlay && !paused && impacts && impactClip)
                    impacts.PlayOneShot(impactClip);
                pose.lastImpact = hit;
                PresentCrew(actor, pose, phase, enter, contact, normal, body);
            }
            if (!showHands && firstPerson != null) firstPerson.root.gameObject.SetActive(false);
            if ((!usable || overlay || !session.IsRepairing(session.LocalActor)) && impacts && impacts.isPlaying) impacts.Stop();
            removed.Clear();
            foreach (var pair in poses)
                if (!session.State.actors.Exists(actor => actor.id == pair.Key)) removed.Add(pair.Key);
            foreach (int id in removed)
            {
                var pose = poses[id];
                pose.right?.Restore(); pose.left?.Restore();
                if (pose.tools != null && pose.tools.root) Destroy(pose.tools.root.gameObject);
                poses.Remove(id);
            }
        }

        void PresentCrew(ActorState actor, RepairPose pose, float phase, float enter,
            Vector3 contact, Vector3 normal, Quaternion body)
        {
            if (!session.ActorViews.TryGetValue(actor.id, out var view) || !view) return;
            // The local first-person avatar is hidden. Avoid constructing a
            // second hammer and binding its arm rig when repair first starts.
            if (!view.activeInHierarchy)
            {
                if (pose.tools != null) pose.tools.root.gameObject.SetActive(false);
                return;
            }
            BindCrewArms(pose, view);
            if (pose.tools == null) pose.tools = BuildTools(false);
            pose.tools.root.gameObject.SetActive(true);
            if (pose.actorRig) pose.actorRig.SetPropMode(0);
            AnimateTools(pose.tools, phase, enter, contact, normal, session.ActorWorld(actor), body);
            Vector3 rightGrip = pose.tools.hammer.position;
            Vector3 leftGrip = pose.tools.leftHand.position;
            Quaternion hammerHand = pose.tools.hammer.rotation * Quaternion.Euler(90, 0, 0);
            pose.right?.Pose(rightGrip - hammerHand * Vector3.up * .04f,
                session.ActorWorld(actor) + body * new Vector3(.48f, 1.04f, .16f),
                hammerHand);
            pose.left?.Pose(leftGrip + normal * .015f,
                session.ActorWorld(actor) + body * new Vector3(-.46f, 1.04f, .16f),
                pose.tools.leftHand.rotation * Quaternion.Euler(90, 0, 0));
        }

        void BindCrewArms(RepairPose pose, GameObject view)
        {
            if (pose.view != view)
            {
                pose.right?.Restore(); pose.left?.Restore();
                if (pose.tools != null && pose.tools.root) Destroy(pose.tools.root.gameObject);
                pose.tools = null;
                pose.view = view;
                pose.actorRig = view.GetComponent<MaydayActor>();
                pose.right = FindArm(view.transform, "R");
                pose.left = FindArm(view.transform, "L");
                // The delivery uses Blender's character-side naming. Match the visible sides
                // in Unity instead of assuming that a source bone's X axis is the hand side.
                if (pose.right != null && pose.left != null &&
                    view.transform.InverseTransformPoint(pose.right.upper.position).x <
                    view.transform.InverseTransformPoint(pose.left.upper.position).x)
                    (pose.right, pose.left) = (pose.left, pose.right);
            }
        }

        void PresentSingleHandCarry(ActorState actor, RepairPose pose)
        {
            if (actor.down || session.IsRepairing(actor) || session.IsSwimming(actor)) return;
            var item = session.Item(actor.held);
            if (item == null || item.consumed || item.owner != actor.id) return;
            if (item.kind != (int)ItemKind.Water && item.kind != (int)ItemKind.Extinguisher && item.kind != (int)ItemKind.FlareGun) return;
            if (!session.ActorViews.TryGetValue(actor.id, out var view) || !view || !view.activeInHierarchy) return;
            BindCrewArms(pose, view);
            if (pose.left == null || !pose.actorRig || !pose.actorRig.PropSocket) return;
            var arm = pose.left;
            float length = Vector3.Distance(arm.upper.position, arm.forearm.position) +
                Vector3.Distance(arm.forearm.position, arm.hand.position);
            if (length < .001f) return;
            // Relax only the empty arm, with a soft elbow and unchanged bone lengths.
            // The animated right hand and prop socket retain the exact carry contact.
            Vector3 down = view.transform.TransformDirection(new Vector3(-.5f, -.86f, .06f)).normalized;
            Vector3 target = arm.upper.position + down * (length * .93f);
            Vector3 pole = arm.upper.position + view.transform.TransformDirection(new Vector3(-.42f, -.18f, -.08f));
            Quaternion propRotation = pose.actorRig.PropSocket.rotation * Quaternion.Euler(-90, 0, 0);
            Quaternion handRotation = Quaternion.FromToRotation(propRotation * Vector3.forward, down) * arm.hand.rotation;
            arm.Pose(target, pole, handRotation);
        }

        static Arm FindArm(Transform root, string side)
        {
            Transform upper = null, forearm = null, hand = null;
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "DEF_upper_arm." + side) upper = bone;
                else if (bone.name == "DEF_forearm." + side) forearm = bone;
                else if (bone.name == "DEF_hand." + side) hand = bone;
            }
            return upper && forearm && hand ? new Arm { upper = upper, forearm = forearm, hand = hand } : null;
        }

        static Tools BuildTools(bool hands)
        {
            // World-space tools use the same scale and depth for the worker and other players.
            // Keeping them outside the camera/character hierarchy also avoids scaled grips.
            var tools = new Tools { root = MaydayModels.Root(hands ? "Aircraft repair hands" : "Crew aircraft repair hammer", null).transform };
            tools.hammer = MaydayModels.Root("Hammer grip", tools.root).transform;
            var library = MaydayPropLibrary.Current;
            if (library && library.repairHammer)
            {
                var visual = Object.Instantiate(library.repairHammer, tools.hammer, false);
                visual.name = "Delivered Repair Hammer";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
            }
            else
            {
                MaydayModels.Box("Ash handle", tools.hammer, new(0, .105f, 0), new(.045f, .43f, .047f), MaydayModels.Wood, false);
                MaydayModels.Box("Rubber grip", tools.hammer, new(0, -.025f, 0), new(.056f, .18f, .058f), MaydayModels.Dark, false);
                MaydayModels.Box("Forged hammer head", tools.hammer, new(0, .30f, 0), new(.12f, .105f, .24f), MaydayModels.Metal, false);
                MaydayModels.Box("Hammer striking face", tools.hammer, new(0, .30f, .135f), new(.115f, .12f, .04f), MaydayModels.Cream, false);
                MaydayModels.Box("Hammer peen", tools.hammer, new(0, .30f, -.15f), new(.08f, .075f, .09f), MaydayModels.Metal, false);
            }
            tools.leftHand = MaydayModels.Root("Left surface brace", tools.root).transform;
            if (hands)
            {
                var glove = MaydayModels.Mat("Repair work gloves", new Color(.27f, .30f, .28f));
                var sleeve = MaydayModels.Mat("Repair sleeves", new Color(.07f, .22f, .25f));
                MaydayModels.Box("Right glove", tools.hammer, new(0, 0, -.018f), new(.11f, .105f, .12f), glove, false);
                MaydayModels.Box("Right thumb", tools.hammer, new(-.062f, .025f, .024f), new(.045f, .075f, .06f), glove, false, new(0, 0, 15));
                MaydayModels.Box("Left glove", tools.leftHand, Vector3.zero, new(.13f, .16f, .07f), glove, false);
                MaydayModels.Box("Left thumb", tools.leftHand, new(.065f, -.025f, -.006f), new(.05f, .09f, .065f), glove, false);
                tools.rightSleeve = MaydayModels.Box("Right sleeve", tools.root, Vector3.zero, Vector3.one, sleeve, false).transform;
                tools.leftSleeve = MaydayModels.Box("Left sleeve", tools.root, Vector3.zero, Vector3.one, sleeve, false).transform;
                tools.rightUpperSleeve = MaydayModels.Box("Right upper sleeve", tools.root, Vector3.zero, Vector3.one, sleeve, false).transform;
                tools.leftUpperSleeve = MaydayModels.Box("Left upper sleeve", tools.root, Vector3.zero, Vector3.one, sleeve, false).transform;
            }
            tools.sparks = new Transform[3];
            for (int i = 0; i < tools.sparks.Length; i++)
                tools.sparks[i] = MaydayModels.Box("Metal impact glint " + i, tools.root, Vector3.zero,
                    new(.012f, .012f, .045f), MaydayModels.Gold, false).transform;
            foreach (var child in tools.root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 2;
            foreach (var renderer in tools.root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            tools.root.gameObject.SetActive(false);
            return tools;
        }

        // Match the authored rig shoulder. This also lets the repair gate check whether
        // the grip reaches the worker without moving the real strike point off its mesh.
        public static Vector3 ImpactGrip(Vector3 contact, Vector3 normal, Vector3 feet, Quaternion body)
            => contact - ImpactRotation(contact, normal.normalized, feet, body) * HammerFace;

        static Quaternion ImpactRotation(Vector3 contact, Vector3 normal, Vector3 feet, Quaternion body)
        {
            Vector3 shoulder = feet + body * new Vector3(.183f, 1.042f, 0);
            // The shaft lies in the tangent plane and the grip points back towards the
            // shoulder, including on curved undersides where world-up faces into the hull.
            Vector3 surfaceUp = Vector3.ProjectOnPlane(contact - shoulder, normal).normalized;
            if (surfaceUp.sqrMagnitude < .001f)
                surfaceUp = Vector3.ProjectOnPlane(body * Vector3.up, normal).normalized;
            if (surfaceUp.sqrMagnitude < .001f)
                surfaceUp = Vector3.ProjectOnPlane(body * Vector3.forward, normal).normalized;
            return Quaternion.LookRotation(-normal, surfaceUp);
        }

        static void AnimateTools(Tools tools, float phase, float enter, Vector3 contact,
            Vector3 normal, Vector3 feet, Quaternion body)
        {
            normal.Normalize();
            Quaternion surface = ImpactRotation(contact, normal, feet, body);
            Vector3 right = surface * Vector3.right;
            Vector3 surfaceUp = surface * Vector3.up;

            // The swing approaches/recoils along the real surface normal. Its impact pose
            // puts the entire flat hammer face on that surface, for walls and undersides alike.
            float clearance, angle;
            if (phase < .42f) Blend(.13f, .29f, -16, -48, phase / .42f, out clearance, out angle);
            else if (phase < ContactPhase) Blend(.29f, 0, -48, 0, (phase - .42f) / .18f, out clearance, out angle);
            else if (phase < .72f) Blend(0, .095f, 0, -12, (phase - ContactPhase) / .12f, out clearance, out angle);
            else Blend(.095f, .13f, -12, -16, (phase - .72f) / .28f, out clearance, out angle);
            clearance += .22f * (1 - enter);
            Quaternion hammerRotation = surface * Quaternion.Euler(angle, 0, 0);
            Vector3 face = contact + normal * clearance;
            tools.hammer.SetPositionAndRotation(face - hammerRotation * HammerFace, hammerRotation);

            float kick = phase >= ContactPhase && phase < .70f
                ? Mathf.Sin((phase - ContactPhase) / .10f * Mathf.PI) : 0;
            // The glove braces the neighbouring aircraft skin, not an object carried in hand.
            tools.leftHand.SetPositionAndRotation(contact - right * .18f + normal * (.047f + .008f * kick), surface);
            for (int i = 0; i < tools.sparks.Length; i++)
            {
                var spark = tools.sparks[i];
                spark.gameObject.SetActive(kick > .15f && enter > .95f);
                Vector3 scatter = right * ((i - 1) * .065f) + surfaceUp * ((i % 2 == 0 ? 1 : -1) * .045f);
                spark.position = contact + normal * (.013f + .055f * kick) + scatter * kick;
                spark.rotation = surface * Quaternion.Euler(35 + i * 20, i * 110, 20);
            }
        }

        static void Blend(float from, float to, float fromAngle, float toAngle, float time,
            out float clearance, out float angle)
        {
            float smooth = Mathf.SmoothStep(0, 1, time);
            clearance = Mathf.Lerp(from, to, smooth);
            angle = Mathf.Lerp(fromAngle, toAngle, smooth);
        }

        static void PresentSleeves(Tools tools, Vector3 feet, Quaternion body)
        {
            Vector3 rightShoulder = feet + body * new Vector3(.183f, 1.042f, 0);
            Vector3 leftShoulder = feet + body * new Vector3(-.183f, 1.042f, 0);
            Vector3 rightWrist = tools.hammer.position - tools.hammer.forward * .035f;
            Vector3 leftWrist = tools.leftHand.position - tools.leftHand.up * .065f;
            Vector3 rightElbow = Elbow(rightShoulder, rightWrist,
                feet + body * new Vector3(.47f, 1.02f, .13f));
            Vector3 leftElbow = Elbow(leftShoulder, leftWrist,
                feet + body * new Vector3(-.45f, 1.02f, .13f));
            Sleeve(tools.rightUpperSleeve, rightShoulder, rightElbow, .125f);
            Sleeve(tools.leftUpperSleeve, leftShoulder, leftElbow, .125f);
            Sleeve(tools.rightSleeve, rightElbow, rightWrist, .105f);
            Sleeve(tools.leftSleeve, leftElbow, leftWrist, .105f);
        }

        static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 pole)
        {
            Vector3 direction = wrist - shoulder;
            float length = direction.magnitude;
            if (length < .001f) return shoulder;
            direction /= length;
            Vector3 bend = Vector3.ProjectOnPlane(pole - shoulder, direction).normalized;
            if (bend.sqrMagnitude < .001f) bend = Vector3.ProjectOnPlane(Vector3.right, direction).normalized;
            float half = length * .5f;
            float height = Mathf.Sqrt(Mathf.Max(0, .36f * .36f - half * half));
            return shoulder + direction * half + bend * height;
        }

        static void Sleeve(Transform sleeve, Vector3 from, Vector3 to, float width)
        {
            sleeve.position = (from + to) * .5f;
            sleeve.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            sleeve.localScale = new Vector3(width, Vector3.Distance(from, to), width);
        }

        static AudioClip MakeImpactClip()
        {
            const int rate = 24000;
            var samples = new float[rate / 8];
            var noise = new System.Random(7049);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = Mathf.Sin(t * 1430 * Mathf.PI * 2) * Mathf.Exp(-t * 32) * .45f +
                    Mathf.Sin(t * 2317 * Mathf.PI * 2) * Mathf.Exp(-t * 46) * .17f +
                    ((float)noise.NextDouble() * 2 - 1) * Mathf.Exp(-t * 170) * .30f;
                samples[i] *= Mathf.Min(1, i / 12f);
            }
            var clip = AudioClip.Create("Repair metal tap", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void OnDisable()
        {
            if (firstPerson != null && firstPerson.root) firstPerson.root.gameObject.SetActive(false);
            foreach (var pose in poses.Values)
            {
                pose.right?.Restore(); pose.left?.Restore();
                if (pose.tools != null && pose.tools.root) pose.tools.root.gameObject.SetActive(false);
            }
            if (impacts) impacts.Stop();
        }

        void OnDestroy()
        {
            if (firstPerson != null && firstPerson.root) Destroy(firstPerson.root.gameObject);
            foreach (var pose in poses.Values)
                if (pose.tools != null && pose.tools.root) Destroy(pose.tools.root.gameObject);
            if (impacts) Destroy(impacts.gameObject);
            if (impactClip) Destroy(impactClip);
        }
    }
}

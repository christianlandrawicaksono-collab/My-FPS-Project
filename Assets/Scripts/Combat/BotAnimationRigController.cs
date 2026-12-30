using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Mengelola Animation Rigging (IK tangan kiri ke grip senjata, aim tracking spine/head,
    /// dan recoil kick prosedural) untuk bot prajurit Mixamo.
    /// Dipasang pada root bot dan otomatis membangun/menyinkronkan RigBuilder pada child Animator (Bot_MixamoMesh).
    /// Nonaktif bersih saat ragdoll aktif dan pulih normal saat ResetRig() / ronde baru.
    /// </summary>
    public class BotAnimationRigController : MonoBehaviour
    {
        public const string GunRootName = "Enemy_Gun_Mesh";
        public const string GripTargetName = "LeftHand_Grip_Target";
        public const string ElbowHintName = "LeftElbow_Hint";
        public const string AimTargetName = "Aim_Target";
        public const string RigObjectName = "Rig_Combat";
        public const string MuzzleTipName = "Bot_MuzzleTip";

        [Header("Penyelarasan Senjata & Grip (RightHand Local)")]
        [SerializeField] private Vector3 gunLocalPosition = new Vector3(-0.039f, 0.139f, 0.036f);
        [SerializeField] private Vector3 gunLocalEuler = new Vector3(272.67f, 255.09f, 207.14f);
        [SerializeField] private Vector3 leftGripLocalPosition = new Vector3(-0.01f, -0.030f, 0.195f);
        [SerializeField] private Vector3 leftGripLocalEuler = new Vector3(288.0f, 173.2f, 101.3f);
        [SerializeField] private Vector3 leftElbowHintLocalPos = new Vector3(-0.44f, -0.24f, -0.10f);

        [Header("Referensi Rig (Diisi Otomatis)")]
        [SerializeField] private Animator targetAnimator;
        [SerializeField] private RigBuilder rigBuilder;
        [SerializeField] private Rig combatRig;
        [SerializeField] private TwoBoneIKConstraint leftHandIK;
        [SerializeField] private MultiAimConstraint spineAim;
        [SerializeField] private MultiAimConstraint headAim;
        [SerializeField] private Transform gunRoot;
        [SerializeField] private Transform leftGripTarget;
        [SerializeField] private Transform leftElbowHint;
        [SerializeField] private Transform aimTarget;

        [Header("Bobot Aim & Damping")]
        [SerializeField] private float aimSpineWeight = 0.45f;
        [SerializeField] private float aimHeadWeight = 0.85f;
        [SerializeField] private float patrolHeadWeight = 0.0f;
        [SerializeField] private float reloadHeadWeight = 0.25f;
        [SerializeField] private float weightDampSpeed = 10f;
        [SerializeField] private float aimTargetDampSpeed = 12f;
        [SerializeField] private float maxAimHorizontalAngle = 55f;
        [SerializeField] private float maxAimVerticalAngle = 35f;

        [Header("Offsets MultiAim (Mixamo Rifle Idle)")]
        [Tooltip("Offset Y Spine2 untuk mempertahankan stance menyamping Rifle Idle saat membidik.")]
        [SerializeField] private Vector3 spineAimOffset = new Vector3(0f, 51f, 0f);
        [SerializeField] private Vector3 headAimOffset = Vector3.zero;

        [Header("Procedural Recoil Kick")]
        [SerializeField] private float gunKickbackDistance = 0.055f;
        [SerializeField] private float gunMuzzleRiseDegrees = 6.5f;
        [SerializeField] private float spineKickDegrees = 2.8f;
        [SerializeField] private float recoilRecoverySpeed = 16f;

        private bool _rigSuspendedForRagdoll;
        private float _currentLeftHandWeight = 1f;
        private float _currentSpineWeight;
        private float _currentHeadWeight;
        private float _targetLeftHandWeight = 1f;
        private float _targetSpineWeight;
        private float _targetHeadWeight;

        private Vector3 _currentGunRecoilPos;
        private float _currentGunRecoilPitch;
        private float _currentGunRecoilRoll;
        private float _currentSpineRecoilPitch;

        private Vector3 _desiredAimWorldPos;
        private bool _hasExplicitAimTarget;
        private Transform _spine2Bone;
        private Transform _rightHandBone;

        public RigBuilder RigBuilder => rigBuilder;
        public Rig CombatRig => combatRig;
        public Transform GunRoot => gunRoot;
        public Transform MuzzleTip { get; private set; }
        public float CurrentLeftHandIKWeight => leftHandIK != null ? leftHandIK.weight : 0f;
        public float CurrentSpineAimWeight => spineAim != null ? spineAim.weight : 0f;
        public float CurrentHeadAimWeight => headAim != null ? headAim.weight : 0f;
        public bool IsRigActive => !_rigSuspendedForRagdoll && rigBuilder != null && rigBuilder.enabled;

        private static Material _sharedGunMatFallback;

        private void Awake()
        {
            if (!HasValidReferences())
            {
                InitializeRig(null);
            }
            else
            {
                CacheBoneAndMuzzleReferences();
                EnsureRigBuilderGraphReady();
            }

            _desiredAimWorldPos = GetDefaultAimWorldPosition();
            if (aimTarget != null)
            {
                aimTarget.position = _desiredAimWorldPos;
            }
        }

        private void Update()
        {
            if (_rigSuspendedForRagdoll) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float weightLerp = 1f - Mathf.Exp(-weightDampSpeed * dt);
            _currentLeftHandWeight = Mathf.Lerp(_currentLeftHandWeight, _targetLeftHandWeight, weightLerp);
            _currentSpineWeight = Mathf.Lerp(_currentSpineWeight, _targetSpineWeight, weightLerp);
            _currentHeadWeight = Mathf.Lerp(_currentHeadWeight, _targetHeadWeight, weightLerp);

            if (leftHandIK != null) leftHandIK.weight = _currentLeftHandWeight;
            if (spineAim != null) spineAim.weight = _currentSpineWeight;
            if (headAim != null) headAim.weight = _currentHeadWeight;

            // Update Aim Target smoothly clamped to forward cone
            if (aimTarget != null)
            {
                Vector3 goalWorld = _hasExplicitAimTarget
                    ? ClampWorldAimPoint(_desiredAimWorldPos)
                    : GetDefaultAimWorldPosition();
                float aimLerp = 1f - Mathf.Exp(-aimTargetDampSpeed * dt);
                aimTarget.position = Vector3.Lerp(aimTarget.position, goalWorld, aimLerp);
            }

            // Decay recoil spring and apply to Enemy_Gun_Mesh BEFORE PlayableGraph evaluates IK
            // so LeftHand TwoBoneIKConstraint naturally rides the weapon kickback.
            float recoilLerp = 1f - Mathf.Exp(-recoilRecoverySpeed * dt);
            _currentGunRecoilPos = Vector3.Lerp(_currentGunRecoilPos, Vector3.zero, recoilLerp);
            _currentGunRecoilPitch = Mathf.Lerp(_currentGunRecoilPitch, 0f, recoilLerp);
            _currentGunRecoilRoll = Mathf.Lerp(_currentGunRecoilRoll, 0f, recoilLerp);
            _currentSpineRecoilPitch = Mathf.Lerp(_currentSpineRecoilPitch, 0f, recoilLerp);

            if (gunRoot != null)
            {
                gunRoot.localPosition = gunLocalPosition + _currentGunRecoilPos;
                gunRoot.localRotation = Quaternion.Euler(gunLocalEuler) *
                                        Quaternion.Euler(-_currentGunRecoilPitch, 0f, _currentGunRecoilRoll);
            }
        }

        private void LateUpdate()
        {
            if (_rigSuspendedForRagdoll) return;

            // Subtle post-IK upper-chest recoil kick (never mutates during ragdoll)
            if (_spine2Bone != null && Mathf.Abs(_currentSpineRecoilPitch) > 0.01f)
            {
                Vector3 rightAxis = transform.right;
                _spine2Bone.Rotate(rightAxis, -_currentSpineRecoilPitch, Space.World);
            }
        }

        /// <summary>
        /// Mengatur bobot IK dan arah bidikan sesuai status AI saat ini.
        /// Saat reload, weight IK tangan kiri otomatis turun ke 0 agar animasi ganti mag bebas.
        /// </summary>
        public void SetCombatPoseState(bool isAiming, Vector3? targetWorldPos, bool isReloading, bool isFrozen)
        {
            if (_rigSuspendedForRagdoll) return;

            if (isReloading)
            {
                _targetLeftHandWeight = 0f;
                _targetSpineWeight = 0f;
                _targetHeadWeight = reloadHeadWeight;
            }
            else if (isFrozen)
            {
                _targetLeftHandWeight = 1f;
                _targetSpineWeight = 0f;
                _targetHeadWeight = 0f;
            }
            else if (isAiming)
            {
                _targetLeftHandWeight = 1f;
                _targetSpineWeight = aimSpineWeight;
                _targetHeadWeight = aimHeadWeight;
            }
            else
            {
                _targetLeftHandWeight = 1f;
                _targetSpineWeight = 0f;
                _targetHeadWeight = patrolHeadWeight;
            }

            if (targetWorldPos.HasValue && isAiming && !isFrozen)
            {
                _desiredAimWorldPos = targetWorldPos.Value;
                _hasExplicitAimTarget = true;
            }
            else
            {
                _hasExplicitAimTarget = false;
            }
        }

        /// <summary>
        /// Memicu sentakan recoil prosedural singkat saat bot menembak 1 peluru dalam burst.
        /// </summary>
        public void TriggerRecoilKick(float strength = 1f)
        {
            if (_rigSuspendedForRagdoll) return;

            _currentGunRecoilPos = new Vector3(
                Random.Range(-0.008f, 0.008f) * strength,
                0.012f * strength,
                -gunKickbackDistance * strength
            );
            _currentGunRecoilPitch = Mathf.Clamp(_currentGunRecoilPitch + gunMuzzleRiseDegrees * strength, 0f, 14f);
            _currentGunRecoilRoll = Random.Range(-2.5f, 2.5f) * strength;
            _currentSpineRecoilPitch = Mathf.Clamp(_currentSpineRecoilPitch + spineKickDegrees * strength, 0f, 6f);
        }

        /// <summary>
        /// Mengaktifkan atau menonaktifkan Animation Rigging dengan bersih (khusus kontrak ragdoll).
        /// </summary>
        public void SetRigActive(bool active)
        {
            _rigSuspendedForRagdoll = !active;

            if (!active)
            {
                ClearRecoilState();
                if (combatRig != null) combatRig.weight = 0f;
                if (leftHandIK != null) leftHandIK.weight = 0f;
                if (spineAim != null) spineAim.weight = 0f;
                if (headAim != null) headAim.weight = 0f;
                if (rigBuilder != null) rigBuilder.enabled = false;
            }
            else
            {
                if (combatRig != null) combatRig.weight = 1f;
                if (rigBuilder != null)
                {
                    rigBuilder.enabled = true;
                    EnsureRigBuilderGraphReady();
                }
            }
        }

        /// <summary>
        /// Memulihkan rig, pose senjata, dan bobot constraint ke kondisi awal untuk ronde baru.
        /// </summary>
        public void ResetRig()
        {
            _rigSuspendedForRagdoll = false;
            ClearRecoilState();

            _currentLeftHandWeight = 1f;
            _targetLeftHandWeight = 1f;
            _currentSpineWeight = 0f;
            _targetSpineWeight = 0f;
            _currentHeadWeight = patrolHeadWeight;
            _targetHeadWeight = patrolHeadWeight;
            _hasExplicitAimTarget = false;

            if (gunRoot != null)
            {
                gunRoot.localPosition = gunLocalPosition;
                gunRoot.localRotation = Quaternion.Euler(gunLocalEuler);
                gunRoot.localScale = Vector3.one;
            }

            if (aimTarget != null)
            {
                _desiredAimWorldPos = GetDefaultAimWorldPosition();
                aimTarget.position = _desiredAimWorldPos;
            }

            if (combatRig != null) combatRig.weight = 1f;
            if (leftHandIK != null) leftHandIK.weight = _currentLeftHandWeight;
            if (spineAim != null) spineAim.weight = _currentSpineWeight;
            if (headAim != null) headAim.weight = _currentHeadWeight;

            if (rigBuilder != null)
            {
                rigBuilder.enabled = true;
                if (Application.isPlaying)
                {
                    rigBuilder.Build();
                }
            }
        }

        /// <summary>
        /// Memperbarui offset senjata & grip secara live (dipakai saat kalibrasi Editor / tool).
        /// </summary>
        public void ApplyAlignment(Vector3 newGunPos, Vector3 newGunEuler, Vector3 newGripPos, Vector3 newGripEuler, Vector3 newSpineOffset)
        {
            gunLocalPosition = newGunPos;
            gunLocalEuler = newGunEuler;
            leftGripLocalPosition = newGripPos;
            leftGripLocalEuler = newGripEuler;
            spineAimOffset = newSpineOffset;

            if (gunRoot != null)
            {
                gunRoot.localPosition = gunLocalPosition;
                gunRoot.localRotation = Quaternion.Euler(gunLocalEuler);
            }
            if (leftGripTarget != null)
            {
                leftGripTarget.localPosition = leftGripLocalPosition;
                leftGripTarget.localRotation = Quaternion.Euler(leftGripLocalEuler);
            }
            if (spineAim != null)
            {
                var d = spineAim.data;
                d.offset = spineAimOffset;
                spineAim.data = d;
            }
        }

        /// <summary>
        /// Membangun atau menyinkronkan seluruh hierarki senjata, grip target, hint, aim target, dan RigBuilder.
        /// Aman dipanggil berulang (idempotent) di Edit Mode maupun runtime respawn.
        /// </summary>
        public void InitializeRig(Material gunMaterial)
        {
            targetAnimator = GetComponentInChildren<Animator>(true);
            if (targetAnimator == null)
            {
                Debug.LogWarning($"[BotAnimationRigController] Animator tidak ditemukan pada '{name}'.");
                return;
            }

            targetAnimator.applyRootMotion = false;
            Transform animRoot = targetAnimator.transform;

            _rightHandBone = FindBone(targetAnimator, HumanBodyBones.RightHand, "RightHand");
            Transform leftArm = FindBone(targetAnimator, HumanBodyBones.LeftUpperArm, "LeftArm");
            Transform leftForeArm = FindBone(targetAnimator, HumanBodyBones.LeftLowerArm, "LeftForeArm");
            Transform leftHand = FindBone(targetAnimator, HumanBodyBones.LeftHand, "LeftHand");
            _spine2Bone = FindBone(targetAnimator, HumanBodyBones.UpperChest, "Spine2")
                          ?? FindBone(targetAnimator, HumanBodyBones.Chest, "Spine1");
            Transform headBone = FindBone(targetAnimator, HumanBodyBones.Head, "Head");

            // 1. Setup unit-scale Enemy_Gun_Mesh + visual silhouette + LeftHand_Grip_Target + Bot_MuzzleTip
            gunRoot = EnsureGunHierarchy(transform, _rightHandBone, gunMaterial);
            leftGripTarget = gunRoot != null ? FindOrCreateChild(gunRoot, GripTargetName) : null;
            if (leftGripTarget != null)
            {
                leftGripTarget.localPosition = leftGripLocalPosition;
                leftGripTarget.localRotation = Quaternion.Euler(leftGripLocalEuler);
                leftGripTarget.localScale = Vector3.one;
            }

            MuzzleTip = gunRoot != null ? FindOrCreateChild(gunRoot, MuzzleTipName) : null;
            if (MuzzleTip != null)
            {
                MuzzleTip.localPosition = new Vector3(0f, 0.02f, 0.43f);
                MuzzleTip.localRotation = Quaternion.identity;
            }

            // 2. Setup LeftElbow_Hint (parented to Spine2 so it tracks torso crouch/twist naturally)
            Transform hintParent = _spine2Bone != null ? _spine2Bone : animRoot;
            leftElbowHint = FindOrCreateChild(hintParent, ElbowHintName);
            leftElbowHint.localPosition = leftElbowHintLocalPos;
            leftElbowHint.localRotation = Quaternion.identity;
            leftElbowHint.localScale = Vector3.one;

            // 3. Setup Aim_Target (parented to Animator root for clean cleanup & zero dangling refs)
            aimTarget = FindOrCreateChild(animRoot, AimTargetName);
            aimTarget.localPosition = new Vector3(0f, 1.35f, 8.0f);
            aimTarget.localRotation = Quaternion.identity;
            aimTarget.localScale = Vector3.one;

            // 4. Setup RigBuilder & Rig_Combat on Animator GameObject
            rigBuilder = animRoot.GetComponent<RigBuilder>();
            if (rigBuilder == null) rigBuilder = animRoot.gameObject.AddComponent<RigBuilder>();

            Transform rigTrans = FindOrCreateChild(animRoot, RigObjectName);
            rigTrans.localPosition = Vector3.zero;
            rigTrans.localRotation = Quaternion.identity;
            rigTrans.localScale = Vector3.one;
            combatRig = rigTrans.GetComponent<Rig>();
            if (combatRig == null) combatRig = rigTrans.gameObject.AddComponent<Rig>();
            combatRig.weight = 1f;

            // 5. LeftHand TwoBoneIKConstraint
            Transform ikTrans = FindOrCreateChild(rigTrans, "LeftHand_IK");
            leftHandIK = ikTrans.GetComponent<TwoBoneIKConstraint>();
            if (leftHandIK == null) leftHandIK = ikTrans.gameObject.AddComponent<TwoBoneIKConstraint>();
            var ikData = leftHandIK.data;
            ikData.root = leftArm;
            ikData.mid = leftForeArm;
            ikData.tip = leftHand;
            ikData.target = leftGripTarget;
            ikData.hint = leftElbowHint;
            ikData.targetPositionWeight = 1f;
            ikData.targetRotationWeight = 0.65f;
            ikData.hintWeight = 0.45f;
            ikData.maintainTargetPositionOffset = false;
            ikData.maintainTargetRotationOffset = false;
            leftHandIK.data = ikData;
            leftHandIK.weight = 1f;

            // 6. Spine2 MultiAimConstraint
            Transform spineAimTrans = FindOrCreateChild(rigTrans, "Spine_Aim");
            spineAim = spineAimTrans.GetComponent<MultiAimConstraint>();
            if (spineAim == null) spineAim = spineAimTrans.gameObject.AddComponent<MultiAimConstraint>();
            var spineData = spineAim.data;
            spineData.constrainedObject = _spine2Bone;
            var spineSources = new WeightedTransformArray(1);
            spineSources.SetTransform(0, aimTarget);
            spineSources.SetWeight(0, 1f);
            spineData.sourceObjects = spineSources;
            spineData.aimAxis = MultiAimConstraintData.Axis.Z;
            spineData.upAxis = MultiAimConstraintData.Axis.Y;
            spineData.worldUpType = MultiAimConstraintData.WorldUpType.SceneUp;
            spineData.worldUpAxis = MultiAimConstraintData.Axis.Y;
            spineData.maintainOffset = false;
            spineData.offset = spineAimOffset;
            spineData.limits = new Vector2(-35f, 35f);
            spineData.constrainedXAxis = true;
            spineData.constrainedYAxis = true;
            spineData.constrainedZAxis = false;
            spineAim.data = spineData;
            spineAim.weight = 0f;

            // 7. Head MultiAimConstraint
            Transform headAimTrans = FindOrCreateChild(rigTrans, "Head_Aim");
            headAim = headAimTrans.GetComponent<MultiAimConstraint>();
            if (headAim == null) headAim = headAimTrans.gameObject.AddComponent<MultiAimConstraint>();
            var headData = headAim.data;
            headData.constrainedObject = headBone;
            var headSources = new WeightedTransformArray(1);
            headSources.SetTransform(0, aimTarget);
            headSources.SetWeight(0, 1f);
            headData.sourceObjects = headSources;
            headData.aimAxis = MultiAimConstraintData.Axis.Z;
            headData.upAxis = MultiAimConstraintData.Axis.Y;
            headData.worldUpType = MultiAimConstraintData.WorldUpType.SceneUp;
            headData.worldUpAxis = MultiAimConstraintData.Axis.Y;
            headData.maintainOffset = false;
            headData.offset = headAimOffset;
            headData.limits = new Vector2(-45f, 45f);
            headData.constrainedXAxis = true;
            headData.constrainedYAxis = true;
            headData.constrainedZAxis = false;
            headAim.data = headData;
            headAim.weight = patrolHeadWeight;

            // 8. Register RigLayer in RigBuilder cleanly (avoid duplicate layers)
            rigBuilder.layers.Clear();
            rigBuilder.layers.Add(new RigLayer(combatRig, true));
            if (Application.isPlaying)
            {
                rigBuilder.Build();
            }
        }

        private Transform EnsureGunHierarchy(Transform botRoot, Transform rightHandBone, Material gunMaterial)
        {
            Transform parent = rightHandBone != null ? rightHandBone : botRoot;
            Transform existingGun = FindChildRecursive(botRoot, GunRootName);

            GameObject gunObj;
            if (existingGun != null)
            {
                gunObj = existingGun.gameObject;
                // Jika Enemy_Gun_Mesh lama masih memiliki MeshRenderer/Filter di root dengan scale non-uniform,
                // bersihkan komponen mesh dari root agar transform unit-scale bebas distorsi untuk LeftHand_Grip_Target.
                MeshRenderer oldMr = gunObj.GetComponent<MeshRenderer>();
                MeshFilter oldMf = gunObj.GetComponent<MeshFilter>();
                Collider oldCol = gunObj.GetComponent<Collider>();
                if (oldCol != null) SafeDestroy(oldCol);
                if (oldMr != null)
                {
                    if (gunMaterial == null) gunMaterial = oldMr.sharedMaterial;
                    SafeDestroy(oldMr);
                }
                if (oldMf != null) SafeDestroy(oldMf);
            }
            else
            {
                gunObj = new GameObject(GunRootName);
            }

            if (gunObj.transform.parent != parent)
            {
                gunObj.transform.SetParent(parent, false);
            }

            if (rightHandBone != null)
            {
                gunObj.transform.localPosition = gunLocalPosition;
                gunObj.transform.localRotation = Quaternion.Euler(gunLocalEuler);
            }
            else
            {
                gunObj.transform.localPosition = new Vector3(0.30f, 1.12f, 0.45f);
                gunObj.transform.localRotation = Quaternion.identity;
            }
            gunObj.transform.localScale = Vector3.one;

            Material mat = ResolveGunMaterial(gunMaterial);
            BuildGunVisualParts(gunObj.transform, mat);
            return gunObj.transform;
        }

        private static void BuildGunVisualParts(Transform gunParent, Material mat)
        {
            // Minimal rifle silhouette on unit-scale root (no colliders, never affects hitboxes/ragdoll)
            EnsureBoxPart(gunParent, "Gun_Receiver", new Vector3(0f, 0.01f, 0.05f), new Vector3(0.06f, 0.085f, 0.34f), mat);
            EnsureBoxPart(gunParent, "Gun_Handguard", new Vector3(0f, 0.005f, 0.25f), new Vector3(0.055f, 0.065f, 0.19f), mat);
            EnsureBoxPart(gunParent, "Gun_Barrel", new Vector3(0f, 0.02f, 0.38f), new Vector3(0.024f, 0.024f, 0.20f), mat);
            EnsureBoxPart(gunParent, "Gun_Stock", new Vector3(0f, -0.005f, -0.18f), new Vector3(0.045f, 0.075f, 0.20f), mat);
            EnsureBoxPart(gunParent, "Gun_Mag", new Vector3(0f, -0.075f, 0.10f), new Vector3(0.032f, 0.11f, 0.055f), mat, Quaternion.Euler(14f, 0f, 0f));
            EnsureBoxPart(gunParent, "Gun_Grip", new Vector3(0f, -0.055f, -0.04f), new Vector3(0.032f, 0.085f, 0.042f), mat, Quaternion.Euler(-16f, 0f, 0f));
        }

        private static void EnsureBoxPart(Transform parent, string partName, Vector3 localPos, Vector3 localScale, Material mat, Quaternion? localRot = null)
        {
            Transform existing = parent.Find(partName);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = partName;
                go.transform.SetParent(parent, false);
                Collider c = go.GetComponent<Collider>();
                if (c != null) SafeDestroy(c);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;
            if (mat != null)
            {
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
            }
        }

        private static Material ResolveGunMaterial(Material preferred)
        {
            if (preferred != null) return preferred;
            if (_sharedGunMatFallback == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _sharedGunMatFallback = new Material(s) { name = "Mat_BotRifle", color = new Color(0.12f, 0.13f, 0.15f) };
            }
            return _sharedGunMatFallback;
        }

        private void CacheBoneAndMuzzleReferences()
        {
            if (targetAnimator == null) targetAnimator = GetComponentInChildren<Animator>(true);
            if (targetAnimator != null)
            {
                _rightHandBone = FindBone(targetAnimator, HumanBodyBones.RightHand, "RightHand");
                _spine2Bone = FindBone(targetAnimator, HumanBodyBones.UpperChest, "Spine2")
                              ?? FindBone(targetAnimator, HumanBodyBones.Chest, "Spine1");
            }
            if (gunRoot != null)
            {
                MuzzleTip = gunRoot.Find(MuzzleTipName);
            }
        }

        private bool HasValidReferences()
        {
            return targetAnimator != null &&
                   rigBuilder != null &&
                   combatRig != null &&
                   leftHandIK != null &&
                   spineAim != null &&
                   headAim != null &&
                   gunRoot != null &&
                   leftGripTarget != null &&
                   aimTarget != null;
        }

        private void EnsureRigBuilderGraphReady()
        {
            if (rigBuilder == null || combatRig == null) return;
            bool hasLayer = false;
            for (int i = 0; i < rigBuilder.layers.Count; i++)
            {
                if (rigBuilder.layers[i].rig == combatRig)
                {
                    hasLayer = true;
                    break;
                }
            }
            if (!hasLayer)
            {
                rigBuilder.layers.Add(new RigLayer(combatRig, true));
            }
            if (Application.isPlaying && rigBuilder.enabled && !rigBuilder.graph.IsValid())
            {
                rigBuilder.Build();
            }
        }

        private void ClearRecoilState()
        {
            _currentGunRecoilPos = Vector3.zero;
            _currentGunRecoilPitch = 0f;
            _currentGunRecoilRoll = 0f;
            _currentSpineRecoilPitch = 0f;
        }

        private Vector3 GetDefaultAimWorldPosition()
        {
            return transform.position + Vector3.up * 1.35f + transform.forward * 8.0f;
        }

        private Vector3 ClampWorldAimPoint(Vector3 worldPos)
        {
            Vector3 pivot = transform.position + Vector3.up * 1.35f;
            Vector3 localDir = transform.InverseTransformDirection(worldPos - pivot);
            if (localDir.sqrMagnitude < 0.01f) return GetDefaultAimWorldPosition();

            float dist = Mathf.Max(2.0f, localDir.magnitude);
            if (localDir.z < 0.1f) localDir.z = 0.1f;

            float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
            float horizDist = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
            float pitch = Mathf.Atan2(localDir.y, horizDist) * Mathf.Rad2Deg;

            yaw = Mathf.Clamp(yaw, -maxAimHorizontalAngle, maxAimHorizontalAngle);
            pitch = Mathf.Clamp(pitch, -maxAimVerticalAngle, maxAimVerticalAngle);

            Quaternion clampedLocalRot = Quaternion.Euler(-pitch, yaw, 0f);
            Vector3 clampedLocalDir = clampedLocalRot * Vector3.forward;
            return pivot + transform.TransformDirection(clampedLocalDir) * dist;
        }

        private static Transform FindBone(Animator anim, HumanBodyBones boneType, string fallbackSub)
        {
            if (anim != null && anim.isHuman)
            {
                Transform b = anim.GetBoneTransform(boneType);
                if (b != null) return b;
            }
            return anim != null ? FindChildRecursive(anim.transform, fallbackSub) : null;
        }

        private static Transform FindOrCreateChild(Transform parent, string childName)
        {
            Transform found = parent.Find(childName);
            if (found != null) return found;
            GameObject go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform FindChildRecursive(Transform parent, string nameSub)
        {
            if (parent == null) return null;
            if (parent.name.IndexOf(nameSub, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return parent;
            }
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), nameSub);
                if (found != null) return found;
            }
            return null;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        /// <summary>
        /// Helper statis untuk memastikan bot memiliki BotAnimationRigController & rig lengkap.
        /// Dipanggil oleh TacticalArenaBuilder.CreateSingleEnemyBot dan tool migrasi scene.
        /// </summary>
        public static BotAnimationRigController BuildOrEnsureRig(GameObject botObj, Material gunMaterial)
        {
            if (botObj == null) return null;
            BotAnimationRigController ctrl = botObj.GetComponent<BotAnimationRigController>();
            if (ctrl == null) ctrl = botObj.AddComponent<BotAnimationRigController>();
            ctrl.InitializeRig(gunMaterial);
            return ctrl;
        }
    }
}

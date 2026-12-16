using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */

namespace StarterAssets
{
	[RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(StarterAssetsInputs))]
#if ENABLE_INPUT_SYSTEM
	[RequireComponent(typeof(PlayerInput))]
#endif
	public class ThirdPersonController : MonoBehaviour
	{
		[Header("Player")]
		[Tooltip("Move speed of the character in m/s")]
		public float MoveSpeed = 4.5f;
		[Tooltip("Sprint speed of the character in m/s")]
		public float SprintSpeed = 7.0f;
		[Tooltip("How fast the character turns to face movement direction")]
		[Range(0.0f, 0.3f)]
		public float RotationSmoothTime = 0.12f;
		[Tooltip("Acceleration and deceleration")]
		public float SpeedChangeRate = 25.0f;
		[Tooltip("Multiplicador de sensibilidade da câmera (reduzido automaticamente ao mirar)")]
		public float Sensitivity = 1.0f;

		public AudioClip LandingAudioClip;
		public AudioClip[] FootstepAudioClips;
		[Range(0, 1)] public float FootstepAudioVolume = 0.5f;

		[Space(10)]
		[Tooltip("The height the player can jump")]
		public float JumpHeight = 1.2f;
		[Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
		public float Gravity = -15.0f;

		[Space(10)]
		[Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
		public float JumpTimeout = 0.50f;
		[Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
		public float FallTimeout = 0.15f;

		[Header("Player Grounded")]
		[Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
		public bool Grounded = true;
		[Tooltip("Useful for rough ground")]
		public float GroundedOffset = -0.14f;
		[Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
		public float GroundedRadius = 0.28f;
		[Tooltip("What layers the character uses as ground")]
		public LayerMask GroundLayers;

		[Header("Cinemachine")]
		[Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
		public GameObject CinemachineCameraTarget;
		[Tooltip("How far in degrees can you move the camera up")]
		public float TopClamp = 85.0f;
		[Tooltip("How far in degrees can you move the camera down")]
		public float BottomClamp = -80.0f;
		[Tooltip("Additional degrees to override the camera. Useful for fine tuning camera position when locked")]
		public float CameraAngleOverride = 0.0f;
		[Tooltip("For locking the camera position on all axis")]
		public bool LockCameraPosition = false;

		[Header("FPS / Shooter Movement")]
		[Tooltip("Quando ativo, o corpo aponta sempre para a câmera e WASD faz strafe direto.")]
		public bool StrafeMode = false;
		[Tooltip("Suavização dos parâmetros MoveX e MoveY na Blend Tree 2D de strafe.")]
		public float StrafeAnimSmoothSpeed = 10.0f;

		// Ativo se estiver em StrafeMode (1ª pessoa / mira) OU purificando (botão esquerdo)
		public bool IsStrafing => StrafeMode || _purifyStrafe;

		// cinemachine
		private float _cinemachineTargetYaw;
		private float _cinemachineTargetPitch;

		// player
		private float _speed;
		private float _animationBlend;
		private float _targetRotation = 0.0f;
		private float _rotationVelocity;
		private float _verticalVelocity;
		private float _terminalVelocity = 53.0f;
		private Vector3 _lastStrafeDirection = Vector3.forward;
		private bool _rotateOnMove = true;
		private bool _purifyStrafe = false;

		// strafe animation blend
		private float _animMoveX;
		private float _animMoveY;
		private bool _hasStrafeAnimParams;

		// timeout deltatime
		private float _jumpTimeoutDelta;
		private float _fallTimeoutDelta;

		// animation IDs
		private int _animIDSpeed;
		private int _animIDGrounded;
		private int _animIDJump;
		private int _animIDFreeFall;
		private int _animIDMotionSpeed;
		private int _animIDIsStrafing;
		private int _animIDMoveX;
		private int _animIDMoveY;

#if ENABLE_INPUT_SYSTEM
		private PlayerInput _playerInput;
#endif
		private Animator _animator;
		private CharacterController _controller;
		private StarterAssetsInputs _input;
		private GameObject _mainCamera;

		private const float _threshold = 0.01f;

		private bool _hasAnimator;

		private bool IsCurrentDeviceMouse
		{
			get
			{
#if ENABLE_INPUT_SYSTEM
				return _playerInput != null && _playerInput.currentControlScheme == "KeyboardMouse";
#else
				return false;
#endif
			}
		}

		public void SetStrafeMode(bool enabled)
		{
			StrafeMode = enabled;
			SyncDirectionOnStrafeChange();
		}

		public void SetPurifyStrafe(bool enabled)
		{
			_purifyStrafe = enabled;
			SyncDirectionOnStrafeChange();
		}

		public void SetSensitivity(float newSensitivity)
		{
			Sensitivity = newSensitivity;
		}

		public void SetRotateOnMove(bool newRotateOnMove)
		{
			_rotateOnMove = newRotateOnMove;
		}

		private void SyncDirectionOnStrafeChange()
		{
			_targetRotation = transform.eulerAngles.y;
			_lastStrafeDirection = transform.forward;
		}

		private void Awake()
		{
			if (_mainCamera == null)
			{
				_mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
			}
		}

		private void Start()
		{
			_hasAnimator = TryGetComponent(out _animator);
			_controller = GetComponent<CharacterController>();
			_input = GetComponent<StarterAssetsInputs>();
#if ENABLE_INPUT_SYSTEM
			_playerInput = GetComponent<PlayerInput>();
#endif

			AssignAnimationIDs();
			CacheStrafeAnimationParameters();

			if (CinemachineCameraTarget != null)
			{
				_cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;
				_cinemachineTargetPitch = 0.0f;
				CinemachineCameraTarget.transform.rotation = Quaternion.Euler(
					_cinemachineTargetPitch + CameraAngleOverride,
					_cinemachineTargetYaw,
					0.0f
				);
			}

			_targetRotation = transform.eulerAngles.y;
			_lastStrafeDirection = transform.forward;

			_jumpTimeoutDelta = JumpTimeout;
			_fallTimeoutDelta = FallTimeout;
		}

		private void Update()
		{
			_hasAnimator = TryGetComponent(out _animator);

			JumpAndGravity();
			GroundedCheck();
			Move();
		}

		private void LateUpdate()
		{
			CameraRotation();
		}

		private void AssignAnimationIDs()
		{
			_animIDSpeed = Animator.StringToHash("Speed");
			_animIDGrounded = Animator.StringToHash("Grounded");
			_animIDJump = Animator.StringToHash("Jump");
			_animIDFreeFall = Animator.StringToHash("FreeFall");
			_animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
			_animIDIsStrafing = Animator.StringToHash("IsStrafing");
			_animIDMoveX = Animator.StringToHash("MoveX");
			_animIDMoveY = Animator.StringToHash("MoveY");
		}

		private void CacheStrafeAnimationParameters()
		{
			if (!_hasAnimator || _animator.runtimeAnimatorController == null)
			{
				_hasStrafeAnimParams = false;
				return;
			}

			bool hasIsStrafing = false;
			bool hasMoveX = false;
			bool hasMoveY = false;

			foreach (AnimatorControllerParameter param in _animator.parameters)
			{
				if (param.nameHash == _animIDIsStrafing) hasIsStrafing = true;
				else if (param.nameHash == _animIDMoveX) hasMoveX = true;
				else if (param.nameHash == _animIDMoveY) hasMoveY = true;
			}

			_hasStrafeAnimParams = hasIsStrafing && hasMoveX && hasMoveY;
		}

		private void GroundedCheck()
		{
			Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
			Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);

			if (_hasAnimator)
			{
				_animator.SetBool(_animIDGrounded, Grounded);
			}
		}

		private void CameraRotation()
		{
			if (_input.look.sqrMagnitude >= _threshold && !LockCameraPosition)
			{
				// No Starter Assets atualizado, o mouse usa delta por frame (1.0f) e o gamepad usa Time.deltaTime
				float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

				_cinemachineTargetYaw += _input.look.x * deltaTimeMultiplier * Sensitivity;
				_cinemachineTargetPitch += _input.look.y * deltaTimeMultiplier * Sensitivity;
			}

			_cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);
			_cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

			if (IsStrafing && _rotateOnMove)
			{
				transform.rotation = Quaternion.Euler(0.0f, _cinemachineTargetYaw, 0.0f);
			}

			if (CinemachineCameraTarget != null)
			{
				CinemachineCameraTarget.transform.rotation = Quaternion.Euler(
					_cinemachineTargetPitch + CameraAngleOverride,
					_cinemachineTargetYaw,
					0.0f
				);
			}
		}

		private void Move()
		{
			float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;
			if (_input.move == Vector2.zero) targetSpeed = 0.0f;

			float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

			float speedOffset = 0.1f;
			float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

			if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
			{
				_speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);
				_speed = Mathf.Round(_speed * 1000f) / 1000f;
			}
			else
			{
				_speed = targetSpeed;
			}

			_animationBlend = Mathf.Lerp(_animationBlend, targetSpeed, Time.deltaTime * SpeedChangeRate);
			if (_animationBlend < 0.01f) _animationBlend = 0f;

			Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;
			Vector3 targetDirection;

			if (IsStrafing)
			{
				if (_rotateOnMove)
				{
					transform.rotation = Quaternion.Euler(0.0f, _cinemachineTargetYaw, 0.0f);
				}

				if (_input.move != Vector2.zero)
				{
					Quaternion cameraYaw = Quaternion.Euler(0.0f, _cinemachineTargetYaw, 0.0f);
					Vector3 forward = cameraYaw * Vector3.forward;
					Vector3 right = cameraYaw * Vector3.right;
					_lastStrafeDirection = (forward * inputDirection.z + right * inputDirection.x).normalized;
				}

				targetDirection = _lastStrafeDirection;
			}
			else
			{
				if (_input.move != Vector2.zero)
				{
					float camYaw = _mainCamera != null ? _mainCamera.transform.eulerAngles.y : _cinemachineTargetYaw;
					_targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg + camYaw;
					float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity, RotationSmoothTime);

					if (_rotateOnMove)
					{
						transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
					}
				}

				targetDirection = Quaternion.Euler(0.0f, _targetRotation, 0.0f) * Vector3.forward;
			}

			_controller.Move(targetDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

			UpdateMovementAnimations(targetDirection, inputMagnitude);
		}

		private void UpdateMovementAnimations(Vector3 worldMoveDirection, float inputMagnitude)
		{
			if (!_hasAnimator) return;

			_animator.SetFloat(_animIDSpeed, _animationBlend);
			_animator.SetFloat(_animIDMotionSpeed, inputMagnitude);

			if (!_hasStrafeAnimParams) return;

			float targetMoveX = 0f;
			float targetMoveY = 0f;

			if (IsStrafing && _input.move != Vector2.zero)
			{
				Vector3 localMove = transform.InverseTransformDirection(worldMoveDirection.normalized);
				float normalizedWalk = Mathf.Clamp01(_speed / Mathf.Max(MoveSpeed, 0.01f));

				targetMoveX = localMove.x * normalizedWalk;
				targetMoveY = localMove.z * normalizedWalk;
			}

			_animMoveX = Mathf.Lerp(_animMoveX, targetMoveX, Time.deltaTime * StrafeAnimSmoothSpeed);
			_animMoveY = Mathf.Lerp(_animMoveY, targetMoveY, Time.deltaTime * StrafeAnimSmoothSpeed);

			if (Mathf.Abs(_animMoveX) < 0.005f) _animMoveX = 0f;
			if (Mathf.Abs(_animMoveY) < 0.005f) _animMoveY = 0f;

			_animator.SetBool(_animIDIsStrafing, IsStrafing);
			_animator.SetFloat(_animIDMoveX, _animMoveX);
			_animator.SetFloat(_animIDMoveY, _animMoveY);
		}

		private void JumpAndGravity()
		{
			if (Grounded)
			{
				_fallTimeoutDelta = FallTimeout;

				if (_hasAnimator)
				{
					_animator.SetBool(_animIDJump, false);
					_animator.SetBool(_animIDFreeFall, false);
				}

				if (_verticalVelocity < 0.0f)
				{
					_verticalVelocity = -2f;
				}

				if (_input.jump && _jumpTimeoutDelta <= 0.0f)
				{
					_verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);

					if (_hasAnimator)
					{
						_animator.SetBool(_animIDJump, true);
					}
				}

				if (_jumpTimeoutDelta >= 0.0f)
				{
					_jumpTimeoutDelta -= Time.deltaTime;
				}
			}
			else
			{
				_jumpTimeoutDelta = JumpTimeout;

				if (_fallTimeoutDelta >= 0.0f)
				{
					_fallTimeoutDelta -= Time.deltaTime;
				}
				else
				{
					if (_hasAnimator)
					{
						_animator.SetBool(_animIDFreeFall, true);
					}
				}

				_input.jump = false;
			}

			if (_verticalVelocity < _terminalVelocity)
			{
				_verticalVelocity += Gravity * Time.deltaTime;
			}
		}

		private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
		{
			if (lfAngle < -360f) lfAngle += 360f;
			if (lfAngle > 360f) lfAngle -= 360f;
			return Mathf.Clamp(lfAngle, lfMin, lfMax);
		}

		private void OnDrawGizmosSelected()
		{
			Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
			Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

			if (Grounded) Gizmos.color = transparentGreen;
			else Gizmos.color = transparentRed;

			Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
		}

		private void OnFootstep(AnimationEvent animationEvent)
		{
			if (animationEvent.animatorClipInfo.weight > 0.5f && FootstepAudioClips != null && FootstepAudioClips.Length > 0)
			{
				var index = Random.Range(0, FootstepAudioClips.Length);
				AudioSource.PlayClipAtPoint(FootstepAudioClips[index], transform.TransformPoint(_controller.center), FootstepAudioVolume);
			}
		}

		private void OnLand(AnimationEvent animationEvent)
		{
			if (animationEvent.animatorClipInfo.weight > 0.5f && LandingAudioClip != null)
			{
				AudioSource.PlayClipAtPoint(LandingAudioClip, transform.TransformPoint(_controller.center), FootstepAudioVolume);
			}
		}
	}
}
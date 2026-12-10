using Games.Rebuilt.Components;
using Games.Rebuilt.Robots;
using MoSimLib;
using RobotFramework.Components;
using RobotFramework.Controllers.PidSystems;
using RobotFramework.Enums;
using UnityEngine;
using UnityEngine.Serialization;

public class ColumbusSpaceProgram : RebuiltRobotBase
{
    // Joints and rollers: add serialized GenericJoint / RollerGroup references here.
        [Header("Joints")]
        [SerializeField] private GenericJoint ShooterHoodJoint;
        [SerializeField] private GenericJoint IntakePivotJoint;

        [Header("Rollers")]
        [SerializeField] private RollerGroup intakeRollers;
        [SerializeField] private RollerGroup shooterRollers;

        [Header("indexerRollers")]
        [SerializeField] private RollerGroup floorRollers;

        [Header("Shoot On The Move")]
        [SerializeField] private SOTMSettings sotmSettings;
        [Header("Alliance Zone Interpolation")]
        [FormerlySerializedAs("flywheelInterpolation")]
        [SerializeField] private RebuiltInterpolation allianceZoneFlywheelInterpolation;
        [FormerlySerializedAs("hoodInterpolation")]
        [SerializeField] private RebuiltInterpolation allianceZoneHoodInterpolation;

        [Header("Pass Zone Interpolation")]
        [SerializeField] private RebuiltInterpolation passZoneFlywheelInterpolation;
        [SerializeField] private RebuiltInterpolation passZoneHoodInterpolation;

        [Header("PIDS")]
        [SerializeField] private PidConstants verticalHopperPidConstants;
        [SerializeField] private PidConstants verticalHopperBringdownPidConstants;
        [SerializeField] private PidConstants horizontalHopperPidConstants;
        [SerializeField] private PidConstants intakePidConstants;
        [SerializeField] private PidConstants hoodPidConstants;
        [SerializeField] private PidConstants hoodShootingPidConstants;
        private RebuiltAutoAimController aim;
        private Rigidbody robotRigidbody;

    // Interpolations: add serialized RebuiltInterpolation references here.

    //SAY WHAT

    // Mechanism values: add serialized angles, distances, and speeds here.
    [Header("Mech-tuned Values")]
    [SerializeField] private double dist;
    [SerializeField] private double shooterAnglePose;
    [SerializeField] private double intakeDownPose;
    [SerializeField] private double intakeUpPose;
    [SerializeField] private float intakeRPM;

    // Runtime state: add target positions, toggles, and the auto-aim controller here.
    private float targetIntakeAngle;
    private bool intakeDeployed;

    protected override void Init()
    {
        // the purpose of this init step is to initialize the position PID, the velocity PID params, as well as the interpolation maps
        //dont forget about the initial toggle states.

        if (IntakePivotJoint != null)
        {
            IntakePivotJoint.SetPid(intakePidConstants);
        }

        if (ShooterHoodJoint != null)
        {
            ShooterHoodJoint.SetPid(hoodPidConstants);
        }

        if (allianceZoneFlywheelInterpolation != null)
        {
            allianceZoneFlywheelInterpolation.Initialize(this);
        }
        if (allianceZoneHoodInterpolation != null)
        {
            allianceZoneHoodInterpolation.Initialize(this);
        }
        if (passZoneFlywheelInterpolation != null)
        {
            passZoneFlywheelInterpolation.Initialize(this);
        }
        if (passZoneHoodInterpolation != null)
        {
            passZoneHoodInterpolation.Initialize(this);
        }

        targetIntakeAngle = (float)intakeUpPose;
        intakeDeployed = false;
        aim = GetComponent<RebuiltAutoAimController>();
        robotRigidbody = GetComponent<Rigidbody>();

        Scheduler.AddSubsystems(Intake, Hopper, Shooter, HandleAutoAim, Climber);
        Scheduler.AddProtectedSystem(UpdateJoints);
        Scheduler.AddLateRecursive(UpdatePids);
    }

    private void UpdatePids()
    {
        if (IntakePivotJoint != null)
        {
            IntakePivotJoint.UpdatePid(intakePidConstants);
        }

        if (ShooterHoodJoint != null)
        {
            ShooterHoodJoint.UpdatePid(hoodPidConstants);
        }
    }

    private void Climber()
    {
        // TODO: Read ClimbAction and choose the climber target.
    }

    private void Intake()
    {
        if (StowAction.IsPressed())
        {
            intakeDeployed = false;
            targetIntakeAngle = (float)intakeUpPose;
            intakeRollers?.Stop();
        }
        else if (IntakeAction.IsPressed())
        {
            intakeDeployed = true;
            targetIntakeAngle = (float)intakeDownPose;
            intakeRollers?.SetRpm(intakeRPM);
        }
        else if (intakeDeployed)
        {
            targetIntakeAngle = (float)intakeDownPose;
            intakeRollers?.Stop();
        }
        else
        {
            targetIntakeAngle = (float)intakeUpPose;
            intakeRollers?.Stop();
        }
    }

    private void Hopper()
    {
        // TODO: Choose the hopper target and indexer behavior.

    }

    private void HandleAutoAim()
        {
            if (aim == null)
            {
                return;
            }

            if (OuttakeAction && InAllianceZone())
            {
                aim.SetDefaultMap(DefaultMap.Hub);
                aim.SetCustomTarget(GetTimeOfFlightTarget(aim.GetCurrentTarget()));
                aim.Aim();
            } // omitted the elif is passshot
            else
            {
                aim.SetDefaultMap(DefaultMap.Hub);
                aim.SetCustomTarget(GetTimeOfFlightTarget(aim.GetCurrentTarget()));
                if (allianceZoneFlywheelInterpolation != null)
                {
                    allianceZoneFlywheelInterpolation.SetDefaultMap(DefaultMap.Hub);
                }
                if (allianceZoneHoodInterpolation != null)
                {
                    allianceZoneHoodInterpolation.SetDefaultMap(DefaultMap.Hub);
                }
                ApplyTimeOfFlightToInterpolation(
                    allianceZoneFlywheelInterpolation,
                    allianceZoneHoodInterpolation);
            }
        }
        private void ApplyTimeOfFlightToInterpolation(
            RebuiltInterpolation flywheelInterpolation,
            RebuiltInterpolation hoodInterpolation)
        {
            if (flywheelInterpolation == null || hoodInterpolation == null)
            {
                return;
            }

            Vector3 compensatedTarget = GetTimeOfFlightTarget(flywheelInterpolation.GetCurrentTarget());
            flywheelInterpolation.SetCustomTarget(compensatedTarget);
            hoodInterpolation.SetCustomTarget(compensatedTarget);
        }

    private Vector3 GetTimeOfFlightTarget(Vector3 target)
        {
            if (robotRigidbody == null)
            {
                return target;
            }

            Vector3 fieldVelocity = robotRigidbody.velocity;
            fieldVelocity.y = 0f;
            return target - fieldVelocity * sotmSettings.timeOfFlight;
        }

    private void Shooter()
    {

        // TODO: Gate feeding on shooting inputs and alignment; set flywheel / hood targets.
        // Call SetInterpMap() when selecting the shot's interpolation maps.

    }

    private void SetInterpMap()
    {
        // TODO: Select the hub / pass maps for the flywheel and hood.
    }

    private void UpdateJoints()
    {
        if (IntakePivotJoint != null)
        {
            IntakePivotJoint.SetTargetAngle(targetIntakeAngle).withAxis(JointAxis.X);
        }
    }

    private void WobbleIntake()
    {
        // TODO: Adjust the intake target to clear a jam or agitate fuel.

    }
}

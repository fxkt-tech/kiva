using UnityEngine;
using UnityEngine.Rendering.Universal;

public sealed class WorkshopMotor : MonoBehaviour
{
    public const float BirdScale=.68f, HalfHeight=.60f*BirdScale;
    const float EyeOffset=.90f*BirdScale-HalfHeight;
    public Camera Eyes { get; private set; }
    public Rigidbody Body { get; private set; }
    public bool Grounded { get; private set; }
    public bool JetpackPowered => jetpack.Powered;
    public bool JetpackHighThrust => jetpack.HighThrust;
    public float Yaw { get; private set; }
    float pitch,roll;
    float footRadius;
    bool jump,steerJump;
    Vector2 movement;
    Vector3 exitStart;
    public bool CrossedThisStep { get; private set; }
    public Vector3 EntryCenter { get; private set; }
    public Vector3 ExitCenter { get; private set; }
    double exitTick=double.NegativeInfinity;
    [SerializeField] VermilionBird bird;
    [SerializeField] RocketPack jetpack;
    [SerializeField] GameObject gun;
    WorkshopPortals portals;
    PlayerAudio movementAudio;

    public void Bind(WorkshopPortals pair)
    {
        portals = pair;
        movementAudio = GetComponent<PlayerAudio>();
        Body = GetComponent<Rigidbody>();
        footRadius = GetComponent<CapsuleCollider>().radius;
        Eyes = GetComponentInChildren<Camera>(true);
        AudioManager.Instance.FollowView(Eyes.transform);
        Eyes.GetUniversalAdditionalCameraData().requiresColorTexture = true;
    }

    public void Equip(WorkshopGear inventory){
        jetpack.gameObject.SetActive((inventory & WorkshopGear.Jetpack)!=0);
        gun.SetActive((inventory & WorkshopGear.Gun)!=0);
    }

    public void Spawn(Vector3 feet,float heading,float tilt)
    {
        Body.position=feet+Vector3.up*(HalfHeight+.035f);
        transform.position=Body.position;
        Body.linearVelocity=Body.angularVelocity=Vector3.zero;
        Yaw=heading;pitch=tilt;roll=0;
        exitTick=double.NegativeInfinity;
        Grounded=steerJump=false;
        movementAudio.ResetMovement();
        jetpack.ShutDown();
        StopInput();
        bird.Face(Yaw);
        Look();
    }

    public void StopInput(){movement=Vector2.zero;jump=false;jetpack.ClearControls();}

    public void InputFrame(WorkshopInput input)
    {
        Yaw+=input.turn.x;
        pitch=Mathf.Clamp(pitch+input.turn.y,-89,89);
        Eyes.fieldOfView=GameSettings.Current.fieldOfView;
        roll=Mathf.MoveTowards(roll,0,240*Time.deltaTime);
        movement=input.movement;
        if(jetpack.isActiveAndEnabled)jetpack.InputFrame(input,Quaternion.Euler(pitch,Yaw,roll));
        if(input.spacePressed && Grounded && !jetpack.Powered)jump=true;
        Look(Time.inFixedTimeStep);
    }

    public void Step()
    {
        var velocity=Body.linearVelocity;
        const float groundMargin=.085f, minGroundNormalY=.62f;
        float reach=HalfHeight+groundMargin+footRadius*(1f/minGroundNormalY-1f);
        Grounded=Physics.Raycast(Body.position,Vector3.down,out var ground,reach,~0,QueryTriggerInteraction.Ignore)
            && ground.normal.y>=minGroundNormalY && Vector3.Dot(velocity,ground.normal)<=.15f
            && ground.distance<=HalfHeight+groundMargin+footRadius*(1f/ground.normal.y-1f);
        var walk=Quaternion.Euler(0,Yaw,0)*new Vector3(movement.x,0,movement.y);
        if(jetpack.Powered){
            steerJump=false;
            movementAudio.ResetMovement();
            velocity=jetpack.Fly(velocity,Quaternion.Euler(pitch,Yaw,roll),movement,walk);
            Body.AddForce(-Physics.gravity,ForceMode.Acceleration);
        }else{
            movementAudio.Sample(Body.position, velocity.y, ground, Grounded, movement.sqrMagnitude > .001f, Grounded && jump);
            velocity=WalkOrJump(velocity,walk,ground.normal);
        }
        jump=false;
        Body.linearVelocity=velocity;
        CrossPortal(velocity);
    }

    Vector3 WalkOrJump(Vector3 velocity,Vector3 walk,Vector3 normal)
    {
        if(Grounded){
            steerJump=false;
            // A capsule rides higher above a slope. Drive along its support plane
            // so climbing a ramp does not count as launching into the air.
            var along=Vector3.ProjectOnPlane(velocity,normal);
            var target=Vector3.ProjectOnPlane(walk,normal).normalized*(walk.magnitude*4.8f);
            velocity+=Vector3.MoveTowards(along,target,27*Time.fixedDeltaTime)-along;
            if(jump){velocity.y=Mathf.Sqrt(2*.9f*Mathf.Abs(Physics.gravity.y));steerJump=true;}
        }else if(steerJump && movement.sqrMagnitude>.01f){
            var horizontal=new Vector3(velocity.x,0,velocity.z);
            velocity+=Vector3.MoveTowards(horizontal,walk*4.8f,12*Time.fixedDeltaTime)-horizontal;
        }
        return velocity;
    }

    void CrossPortal(Vector3 velocity)
    {
        CrossedThisStep=portals.Crossing(Body.position+Vector3.up*EyeOffset,velocity,out var point,out var turn,out var after,out float overshoot,true);
        if(!CrossedThisStep)return;
        movementAudio.ResetMovement();
        EntryCenter=Body.position-velocity*overshoot;
        exitStart=point-Vector3.up*EyeOffset;
        ExitCenter=exitStart-after*overshoot;
        exitTick=Time.fixedTimeAsDouble;
        Body.position=exitStart;Body.linearVelocity=after;
        steerJump=false;
        var rotated=turn*Quaternion.Euler(pitch,Yaw,roll);
        var f=rotated*Vector3.forward;
        pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y,-1,1))*Mathf.Rad2Deg,-89,89);
        var flat=Vector3.ProjectOnPlane(f,Vector3.up);
        if(flat.sqrMagnitude<.000001f)flat=Vector3.Cross(rotated*Vector3.right,Vector3.up);
        Yaw=Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg;
        roll=Vector3.SignedAngle(Quaternion.Euler(pitch,Yaw,0)*Vector3.up,rotated*Vector3.up,f);
        Look();bird.Face(Yaw);
    }

    void Look(bool physics=false)
    {
        var center=physics?Body.position:transform.position;
        if(!physics && exitTick==Time.fixedTimeAsDouble)
            center=Vector3.Lerp(exitStart,Body.position,(float)((Time.timeAsDouble-exitTick)/Time.fixedDeltaTime));
        var eye=center+Vector3.up*EyeOffset;
        var look=Quaternion.Euler(pitch,Yaw,roll);
        if(portals.Crossing(eye,Body.linearVelocity,out var mapped,out var turn,out _,physics)){eye=mapped;look=turn*look;}
        Eyes.transform.SetPositionAndRotation(eye,look);
    }

    public void Pose(){
        Look();bird.Pose(Body.linearVelocity,Yaw,Grounded,Time.deltaTime);
        jetpack.Pose();
    }
}

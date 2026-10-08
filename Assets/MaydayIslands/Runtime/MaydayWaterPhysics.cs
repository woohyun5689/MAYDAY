using UnityEngine;

namespace Mayday
{
    // The renderer and the host's buoyancy solver use these same travelling waves.
    // x/z: normalised direction, y: amplitude (metres), w: wavelength (metres).
    public static class MaydayWaterPhysics
    {
        public static readonly Vector4[] Waves={
            new(.8f,.38f,.6f,32f),new(-.6f,.20f,.8f,18f),new(.28f,.085f,-.96f,8f)};
        const float Gravity=9.81f, Draft=.55f;
        static readonly Vector3[] Supports={
            new(-2.6f,0,-4),new(2.6f,0,-4),new(-2.6f,0,0),
            new(2.6f,0,0),new(-2.6f,0,4),new(2.6f,0,4)};

        public static float Height(Vector3 position,float time)=>Sample(position,time).x;
        // height, vertical surface velocity, d(height)/dx, d(height)/dz
        public static Vector4 Sample(Vector3 position,float time)
        {
            var sample=new Vector4(MaydayRules.SeaLevel,0,0,0);
            foreach(var wave in Waves)
            {
                float k=2*Mathf.PI/wave.w,omega=Mathf.Sqrt(Gravity*k);
                float phase=k*(wave.x*position.x+wave.z*position.z)-omega*time;
                float cosine=wave.y*Mathf.Cos(phase);
                sample.x+=wave.y*Mathf.Sin(phase);sample.y-=omega*cosine;
                sample.z+=k*wave.x*cosine;sample.w+=k*wave.z*cosine;
            }
            return sample;
        }
        public static float ContactHeight(AircraftState a,Vector3 position,float time)
        {
            var rotation=Quaternion.Euler(a.pitch,a.heading,a.roll);
            float height=float.NegativeInfinity;
            foreach(var support in Supports)
            {
                Vector3 offset=rotation*(support+Vector3.down*MaydayRules.WaterHeight);
                height=Mathf.Max(height,Height(position+offset,time)-offset.y);
            }
            return height;
        }
        public static void Reset(AircraftState a)
        {a.waterVerticalSpeed=a.waterPitchSpeed=a.waterRollSpeed=0;}

        public static void Step(AircraftState a,float time,float dt)
        {
            if(!a.afloat||dt<=0)return;
            // Substeps bound spring stability even when a test or low frame rate
            // supplies a larger tick. Forces and torque are applied at six hull points.
            int steps=Mathf.CeilToInt(dt/.01f);float h=dt/steps;
            for(int step=0;step<steps;step++)
            {
                float t=time-dt+(step+1)*h;
                var rotation=Quaternion.Euler(a.pitch,a.heading,a.roll);
                var yaw=Quaternion.Euler(0,a.heading,0);
                Vector3 angular=yaw*new Vector3(a.waterPitchSpeed,0,a.waterRollSpeed)*Mathf.Deg2Rad;
                Vector3 torque=Vector3.zero;float lift=0;
                foreach(var support in Supports)
                {
                    Vector3 offset=rotation*(support+Vector3.down*(MaydayRules.WaterHeight+Draft));
                    var wave=Sample(a.position+offset,t);
                    float depth=wave.x-a.position.y-offset.y;
                    if(depth<=0)continue;
                    float relative=a.waterVerticalSpeed+Vector3.Cross(angular,offset).y-wave.y;
                    float force=Mathf.Clamp(Gravity*depth/Draft-4.5f*relative,0,Gravity*6)/Supports.Length;
                    lift+=force;torque+=Vector3.Cross(offset,Vector3.up*force);
                }
                Vector3 localTorque=Quaternion.Inverse(yaw)*torque;
                a.waterVerticalSpeed+=(lift-Gravity-.25f*a.waterVerticalSpeed)*h;
                a.waterPitchSpeed+=(localTorque.x/12f*Mathf.Rad2Deg-3.8f*a.waterPitchSpeed)*h;
                a.waterRollSpeed+=(localTorque.z/8f*Mathf.Rad2Deg-3.8f*a.waterRollSpeed)*h;
                a.position.y+=a.waterVerticalSpeed*h;
                a.pitch+=a.waterPitchSpeed*h;a.roll+=a.waterRollSpeed*h;
            }
        }
    }
}

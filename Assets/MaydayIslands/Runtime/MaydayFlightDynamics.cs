using UnityEngine;

namespace Mayday
{
    // A small energy-based flight model for the prototype's short island routes.
    // Speed is airspeed: gravity trades height for speed along the flight path;
    // wind changes ground travel without creating free airspeed.
    public static class MaydayFlightDynamics
    {
        const float Gravity=9.81f;
        const float MaxThrust=5.4f;
        const float ParasiteDrag=.0025f;
        const float InducedDrag=.24f;
        const float StallSpeed=14f;
        public const float CruiseThrottle=.65f;
        public const float ApproachBrakeFadeSpeed=18f;

        public static bool Powered(AircraftState a)=>a.ignition&&!a.engineFault&&a.fuel>0&&a.health[0]>0&&a.health[1]>0&&!a.isolated[0]&&!a.isolated[1];

        public static float AirDensity(float worldHeight)
        {
            // Altitudes are compressed to the same scale as the playable islands.
            float altitude=Mathf.Max(0,worldHeight-MaydayRules.GroundHeight);
            return Mathf.Clamp(Mathf.Exp(-altitude/1800f),.45f,1f);
        }

        static float EngineEfficiency(float health)=>Mathf.Lerp(.45f,1f,Mathf.Clamp01(health/100f));
        static float BankLoad(AircraftState a)=>1f/Mathf.Max(.5f,Mathf.Cos(a.roll*Mathf.Deg2Rad));

        public static float FlightPathPitch(AircraftState a)
        {
            if(!a.airborne)return 0;
            float support=a.speed*a.speed*AirDensity(a.position.y)/(StallSpeed*StallSpeed*BankLoad(a));
            float stall=Mathf.Clamp01(1-support);
            // Below flying speed the flight path drops even with the nose held up.
            // That downward path then gains speed from gravity instead of applying
            // an unrelated fixed vertical speed or an engine-off target speed.
            return Mathf.Clamp(a.pitch+85*stall,-35,85);
        }

        public static Vector3 AirVelocity(AircraftState a)
            =>Quaternion.Euler(FlightPathPitch(a),a.heading,0)*Vector3.forward*a.speed;

        public static float Acceleration(AircraftState a,bool powered,float brake=0)
        {
            brake=Mathf.Clamp01(brake);
            float density=AirDensity(a.position.y);
            float thrust=powered?MaxThrust*Mathf.Clamp01(a.throttle)*EngineEfficiency(a.health[0])*density:0;
            float drag=ParasiteDrag*density*a.speed*a.speed;
            if(!a.airborne)
            {
                // Floats have more resistance than wheels, but a repaired engine
                // can still reach 20 m/s and leave the water without a runway.
                if(a.afloat)return thrust-drag-.6f-.055f*a.speed-.0018f*a.speed*a.speed-brake*6f;
                // Rolling resistance brings an idle/unpowered aircraft fully to a
                // stop, so parking and checkpoint conditions remain reachable.
                return thrust-drag-.55f-.08f*a.speed-brake*7f;
            }
            float load=BankLoad(a);
            float speedRatio=StallSpeed/Mathf.Max(StallSpeed*.6f,a.speed);
            drag+=InducedDrag*load*load*speedRatio*speedRatio/density;
            // A held airbrake provides deliberate approach deceleration without
            // cutting ignition or removing the pilot's existing approach power.
            // Fade it before stall speed; banking/altitude need more airspeed.
            float approachSpeed=ApproachBrakeFadeSpeed*Mathf.Sqrt(load/density);
            drag+=brake*6f*Mathf.InverseLerp(approachSpeed,approachSpeed+6,a.speed);
            float gravity=Gravity*Mathf.Sin(FlightPathPitch(a)*Mathf.Deg2Rad);
            return thrust-drag+gravity;
        }

        public static float EngineFuelRate(AircraftState a,MaydayBalance balance)
        {
            if(!Powered(a))return 0;
            return OperatingFuelRate(a.throttle,a.health[0],a.position.y,a.airborne?AirVelocity(a).y:0,balance);
        }

        static float OperatingFuelRate(float throttle,float engineHealth,float height,float verticalSpeed,MaydayBalance balance)
        {
            float climb=Mathf.Clamp01(verticalSpeed/8f);
            float descent=Mathf.Clamp01(-verticalSpeed/8f);
            float load=1+.25f*climb-.12f*descent;
            float density=Mathf.Lerp(.65f,1f,AirDensity(height));
            float condition=1+.12f*(1-Mathf.Clamp01(engineHealth/100f));
            return MaydayRules.FuelRate(Mathf.Clamp01(throttle),balance)*load*density*condition;
        }

        public static float CruiseSpeed(float engineHealth,float height)
        {
            float density=AirDensity(height);
            float thrust=MaxThrust*CruiseThrottle*EngineEfficiency(engineHealth)*density;
            float drag=ParasiteDrag*density;
            float induced=InducedDrag*StallSpeed*StallSpeed/density;
            float discriminant=Mathf.Max(0,thrust*thrust-4*drag*induced);
            return Mathf.Sqrt((thrust+Mathf.Sqrt(discriminant))/(2*drag));
        }

        public static float RouteFuel(float distance,float engineHealth,float height,MaydayBalance balance)
        {
            float cruiseHeight=Mathf.Max(MaydayRules.GroundHeight+120,height);
            float speed=Mathf.Max(18,CruiseSpeed(engineHealth,cruiseHeight));
            float cruise=OperatingFuelRate(CruiseThrottle,engineHealth,cruiseHeight,0,balance);
            float departure=OperatingFuelRate(.9f,engineHealth,MaydayRules.GroundHeight+40,5,balance);
            // Advisory cruise estimate plus takeoff/climb and a landing reserve;
            // this is guidance for free flight, not a mandatory route fuel gate.
            return cruise*Mathf.Max(0,distance)/speed+departure*35+3;
        }
    }
}

using UnityEngine;

// Identical launch bonus for the mixed race. This is a race rule, not a policy action.
[DefaultExecutionOrder(-900)]
public sealed class FairRaceStart : MonoBehaviour
{
    public const float Duration = 1f;
    public const float Speed = 110f;
    public bool Applied { get; private set; }
    Player player;
    ComputerDriver bot;
    float originalSpeed, remaining;
    void Start() { player=GetComponent<Player>();bot=GetComponent<ComputerDriver>(); }
    void FixedUpdate()
    {
        if (!RACE_MANAGER.RACE_STARTED || RACE_MANAGER.RACE_COMPLETED) return;
        if (!Applied)
        {
            Applied=true;remaining=Duration;
            if(player){originalSpeed=player.boost_speed;player.boost_speed=Speed;player.Boost_time=Duration;}
            if(bot){originalSpeed=bot.Boost_Speed;bot.Boost_Speed=Speed;bot.boost_time=Duration;}
        }
        remaining-=Time.fixedDeltaTime;
        if(remaining<=0)
        {
            if(player)player.boost_speed=originalSpeed;
            if(bot)bot.Boost_Speed=originalSpeed;
            enabled=false;
        }
    }
}

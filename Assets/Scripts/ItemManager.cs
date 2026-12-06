using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;


public class ItemManager : MonoBehaviour
{
    private Player player_script;
    private PlayerSounds playersounds;
    private RivalRaceTactics raceTactics;
    bool start_select = false;
    public GameObject ItemUI;
    public AudioSource PlaySelectsound;
    public AudioSource Selected;

    public Sprite[] items_possible;
    public GameObject[] item_gameobjects;
    public Image your_item;

    [Header("ITEMS")]
    public GameObject shell;
    public GameObject redShell;
    public GameObject banana;
    public GameObject coin;
    public GameObject bobomb;
    public GameObject BlueShell;
    public Transform shellSpawnPos;
    public Transform backshellPos; //also for bananas
    public Transform BananaSpawnPos;
    public Transform coinSpawnPos;

    [HideInInspector]
    public int item_index = 0;
    [HideInInspector]
    public int tripleItemCount = 0;
    [HideInInspector]
    public string current_Item;
    public bool AutoUseItems { get; set; }
    public int ItemsCollected { get; private set; }
    public int AutomaticItemsUsed { get; private set; }
    public string LastAutomaticItem { get; private set; }
    float nextAutomaticUse;
    bool autoIssued;
    string itemBeforeUse;
    int ammoBeforeUse;
    float boostBeforeUse;
    public bool ItemReady => player_script && player_script.hasitem && item_decided;
    bool item_decided = false; //player can only use item once the scroll thingy decides item unless triple
    float GoldenMushroomTimer = 0;
    private bool startMushroomTimer = false;

    //we need to keep track of every self-moving item's waypoints because since we want the item to follow its waypoints from where the player shoots the shell on the track, we have to identify the current waypoint for that shell, or bullet bill, etc
    [HideInInspector]
    public int currentWayPoint = 0;
    [Header("ITEM WAYPOINT SYSTEM")]
    public Transform path;

    public Transform path1;
    public Transform path2;

    [Header("Renderers and Particles For Star Powerup")]
    public Material[] normalMaterials;
    public Renderer[] playerRenderers;
    public Material starMat;
    public GameObject starPS;
    [HideInInspector]
    public bool StarPowerUp;

    [HideInInspector]
    public bool isBullet = false;
    [Header("BulletStuff")]
    public GameObject bulletPlayer;
    public GameObject kart;


    public GameObject CurrentTrailingItem;
    public GameObject[] trailingItems;

    public ParticleSystem coinSparkle;

    [HideInInspector]
    public bool canUseBulletAntigravity = true; 



    // Start is called before the first frame update
    void Start()
    {
        player_script = GetComponent<Player>();
        playersounds = GetComponent<PlayerSounds>();
        raceTactics = GetComponent<RivalRaceTactics>();
        
    }

    // Update is called once per frame
    void Update()
    {
        if (KartGamepad.Blocked) return;

        wayPointSystemCurrent();
        bool useForward = player_script.Controls.GetKeyDown(KeyCode.RightShift);
        bool useBackwards = player_script.Controls.GetKeyDown(KeyCode.LeftControl);
        autoIssued = AutoUseItems && player_script.Controls.Autonomous && RACE_MANAGER.RACE_STARTED &&
            !RACE_MANAGER.RACE_COMPLETED && ItemReady && !string.IsNullOrEmpty(current_Item) &&
            !isBullet && !StarPowerUp && Time.time >= nextAutomaticUse &&
            (!raceTactics || raceTactics.CanUseAutomaticItem(current_Item));
        if (autoIssued)
        {
            bool behind = current_Item == "Banana" || current_Item == "TripleBananas" || current_Item == "Bobomb-Hold";
            useForward = !behind;
            useBackwards = behind;
            nextAutomaticUse = Time.time + .9f;
            itemBeforeUse = current_Item;
            ammoBeforeUse = tripleItemCount;
            boostBeforeUse = player_script.Boost_time;
        }

        if (player_script.hasitem)  //player cas collided with an itembox, and this bool is set true in the onTriggerEnter in the playerscript, and player is in need of an item, so this will start the item select method
        if (player_script.hasitem)  //player cas collided with an itembox, and this bool is set true in the onTriggerEnter in the playerscript, and player is in need of an item, so this will start the item select method
        {
            if (!start_select) //this ensures item select process does not begin until player has used up curret item
            {
                start_select = true;
                StartCoroutine(Item_Select());
            }

            if(GoldenMushroomTimer > 0 && startMushroomTimer)
            {
                GoldenMushroomTimer -= Time.deltaTime;
            }


            if ((useForward || useBackwards) && item_decided && !player_script.HitByBanana_ && !player_script.HitByShell_) //if item array order changes, change the indexes of utility methods and these if statements
            {
                if (current_Item.Equals("GreenShell")) //.Equals, not ==
                {
                    if (useForward)
                    {
                            if (CurrentTrailingItem != null)
                            {
                                CurrentTrailingItem.SetActive(false);
                                CurrentTrailingItem = null;
                            }
                            player_script.Driver.SetTrigger("ThrowForward");
                        item_gameobjects[2].SetActive(true);
                        StartCoroutine(spawnShell(shellSpawnPos, 1));
                            current_Item = ""; //1 use only
                            used_Item_Done();
                        }
                    else if (useBackwards)
                    {
                        if(CurrentTrailingItem == null)
                        {
                                CurrentTrailingItem = trailingItems[0]; //shell on back
                                player_script.Driver.SetBool("hasItem", false);
                                CurrentTrailingItem.SetActive(true);
                                item_gameobjects[item_index].SetActive(false);

                            }
                            else
                            {
                                CurrentTrailingItem.SetActive(false);
                                CurrentTrailingItem = null;
                                
                                player_script.Driver.SetTrigger("ThrowBackward");
                                item_gameobjects[2].SetActive(true);
                                StartCoroutine(spawnShell(backshellPos, -1));
                                if (!StarPowerUp)
                                    player_script.current_face_material = player_script.faces[1]; //look left
                                current_Item = ""; //1 use only
                                used_Item_Done();
                            }
                        
                    }


                    
                }
                else if (current_Item.Equals("TripleGreenShells") && tripleItemCount > 0)
                {

                    if (useForward)
                    {
                        player_script.Driver.SetTrigger("ThrowForward");
                        item_gameobjects[2].SetActive(true);
                        StartCoroutine(spawnShell(shellSpawnPos, 1));
                        tripleItemCount--;
                    }
                    else if (useBackwards)
                    {
                        player_script.Driver.SetTrigger("ThrowBackward");
                        item_gameobjects[2].SetActive(true);
                        StartCoroutine(spawnShell(backshellPos, -1));
                        tripleItemCount--;
                        if (!StarPowerUp)
                            player_script.current_face_material = player_script.faces[1]; //look left
                    }

                    item_gameobjects[item_index].transform.GetChild(tripleItemCount).gameObject.SetActive(false); //turn off one of the 3 shells. Index is valid as we subtracted 1 before

                    if (tripleItemCount < 1) //if you used up all of triple shells, reset everything
                    {
                        current_Item = "";
                        item_gameobjects[item_index].SetActive(false);
                        item_gameobjects[item_index].transform.GetChild(0).gameObject.SetActive(true);
                        item_gameobjects[item_index].transform.GetChild(1).gameObject.SetActive(true);
                        item_gameobjects[item_index].transform.GetChild(2).gameObject.SetActive(true);
                        used_Item_Done();
                    }
                } //THIS IS FOR TRIPLE GREEEN SHELLS
                else if (current_Item.Equals("RedShell"))
                {
                    if (useForward)
                    {
                            if (CurrentTrailingItem != null)
                            {
                                CurrentTrailingItem.SetActive(false);
                                CurrentTrailingItem = null;
                            }
                            player_script.Driver.SetTrigger("ThrowForward");
                        item_gameobjects[4].SetActive(true);
                        StartCoroutine(spawnRedShell(shellSpawnPos, 1));
                        current_Item = ""; //1 use only
                        used_Item_Done();
                    }
                    else if (useBackwards)
                    {
                            if (CurrentTrailingItem == null)
                            {
                                CurrentTrailingItem = trailingItems[1]; //shell on back
                                player_script.Driver.SetBool("hasItem", false);
                                CurrentTrailingItem.SetActive(true);
                                item_gameobjects[item_index].SetActive(false);
                            }
                            else
                            {
                                CurrentTrailingItem.SetActive(false);
                                CurrentTrailingItem = null;
                                player_script.Driver.SetTrigger("ThrowBackward");
                                item_gameobjects[4].SetActive(true);
                                StartCoroutine(spawnRedShell(backshellPos, -1));
                                player_script.current_face_material = player_script.faces[1]; //look left material
                                current_Item = ""; //1 use only
                                used_Item_Done();
                            }
                            
                    }

                    

                }
                else if (current_Item.Equals("TripleRedShells") && tripleItemCount > 0)
                {
                    if (useForward)
                    {
                        player_script.Driver.SetTrigger("ThrowForward");
                        item_gameobjects[4].SetActive(true);
                        StartCoroutine(spawnRedShell(shellSpawnPos, 1));
                        tripleItemCount--;
                    }
                    else if (useBackwards)
                    {
                        player_script.Driver.SetTrigger("ThrowBackward");
                        item_gameobjects[4].SetActive(true);
                        StartCoroutine(spawnRedShell(backshellPos, -1));
                        tripleItemCount--;
                        if (!StarPowerUp)
                            player_script.current_face_material = player_script.faces[1]; //look left
                    }
                    item_gameobjects[item_index].transform.GetChild(tripleItemCount).gameObject.SetActive(false); //turn off one of the 3 shells. Index is valid as we subtracted 1 before

                    if (tripleItemCount < 1) //if you used up all of triple shells, reset everything
                    {
                        current_Item = "";
                        item_gameobjects[item_index].SetActive(false);
                        item_gameobjects[item_index].transform.GetChild(0).gameObject.SetActive(true);
                        item_gameobjects[item_index].transform.GetChild(1).gameObject.SetActive(true);
                        item_gameobjects[item_index].transform.GetChild(2).gameObject.SetActive(true);
                        used_Item_Done();
                    }
                }
                else if (current_Item.Equals("Mushroom"))
                {
                    if (useForward)
                    {
                        player_script.Boost_time = 2f;
                        for (int i = 0; i < player_script.BoostBurstPS.transform.childCount; i++) //boost burst
                        {
                            player_script.BoostBurstPS.transform.GetChild(i).GetComponent<ParticleSystem>().Play(); //left and right included
                        }
                        if (playersounds.Check_if_playing())
                        {
                            playersounds.Mario_Boost_Sounds[playersounds.sound_count].Play();
                            playersounds.sound_count++;
                        }
                        item_gameobjects[item_index].SetActive(false);
                        current_Item = ""; //1 use only
                        used_Item_Done();
                    }
                }
                else if (current_Item.Equals("TripleMushroom") && tripleItemCount > 0)
                {
                    if (useForward)
                    {
                        player_script.Boost_time = 2.5f;
                        tripleItemCount--;
                        for (int i = 0; i < player_script.BoostBurstPS.transform.childCount; i++)
                        {
                            player_script.BoostBurstPS.transform.GetChild(i).GetComponent<ParticleSystem>().Play(); //left and right included
                        }
                        item_gameobjects[item_index].transform.GetChild(tripleItemCount).gameObject.SetActive(false);
                        if (playersounds.Check_if_playing())
                        {
                            playersounds.Mario_Boost_Sounds[playersounds.sound_count].Play();
                            playersounds.sound_count++;
                        }
                        if (tripleItemCount < 1) //if you used up all of triple mushrooms, reset everything
                        {
                            current_Item = "";
                            item_gameobjects[item_index].SetActive(false);
                            item_gameobjects[item_index].transform.GetChild(0).gameObject.SetActive(true);
                            item_gameobjects[item_index].transform.GetChild(1).gameObject.SetActive(true);
                            item_gameobjects[item_index].transform.GetChild(2).gameObject.SetActive(true);
                            used_Item_Done();
                        }
                    }
                }
                else if (current_Item.Equals("Banana"))
                {
                    if (useForward)
                    {
                        if(CurrentTrailingItem != null)
                            {
                                CurrentTrailingItem.SetActive(false);
                                CurrentTrailingItem = null;
                            }
                        player_script.Driver.SetTrigger("ThrowForward");
                        StartCoroutine(spawnBanana(1));
                            current_Item = ""; //1 use only
                            used_Item_Done();
                    }
                    if (useBackwards)
                    {
                            if (CurrentTrailingItem == null)
                            {
                                CurrentTrailingItem = trailingItems[2]; //banana on back
                                player_script.Driver.SetBool("hasItem", false);
                                CurrentTrailingItem.SetActive(true);
                                item_gameobjects[item_index].SetActive(false);
                            }
                            else
                            {
                                StartCoroutine(spawnBanana(-1));
                                CurrentTrailingItem.SetActive(false);
                                CurrentTrailingItem = null;
                                player_script.Driver.SetTrigger("ThrowBackward");
                                if (!StarPowerUp)
                                    player_script.current_face_material = player_script.faces[1]; //look left
                                current_Item = ""; //1 use only
                                used_Item_Done();
                            }
                            
                    }
                    
                }
                else if (current_Item.Equals("TripleBananas"))
                {
                    if (useForward)
                    {
                        player_script.Driver.SetTrigger("ThrowForward");
                        StartCoroutine(spawnBanana(1));
                    }
                    if (useBackwards)
                    {
                        StartCoroutine(spawnBanana(-1));
                        
                        player_script.Driver.SetTrigger("ThrowBackward");
                        if (!StarPowerUp)
                            player_script.current_face_material = player_script.faces[1]; //look left
                    }
                    tripleItemCount--;
                    item_gameobjects[item_index].transform.GetChild(tripleItemCount).gameObject.SetActive(false); //turn off one of the 3 shells. Index is valid as we subtracted 1 before


                    if (tripleItemCount < 1) //if you used up all of triple shells, reset everything
                    {
                        current_Item = "";
                        item_gameobjects[item_index].SetActive(false);
                        item_gameobjects[item_index].transform.GetChild(0).gameObject.SetActive(true);
                        item_gameobjects[item_index].transform.GetChild(1).gameObject.SetActive(true);
                        item_gameobjects[item_index].transform.GetChild(2).gameObject.SetActive(true);
                        used_Item_Done();
                    }
                }
                else if (current_Item.Equals("GoldenMushroom"))
                {
                    if (useForward)
                    {
                        startMushroomTimer = true;
                        player_script.Boost_time = 2f;
                        for (int i = 0; i < player_script.BoostBurstPS.transform.childCount; i++) //boost burst
                        {
                            player_script.BoostBurstPS.transform.GetChild(i).GetComponent<ParticleSystem>().Play(); //left and right included
                        }
                        if (playersounds.Check_if_playing())
                        {
                            playersounds.Mario_Boost_Sounds[playersounds.sound_count].Play();
                            playersounds.sound_count++;
                        }
                        if (GoldenMushroomTimer < 0)
                        {
                            item_gameobjects[item_index].SetActive(false);
                            current_Item = ""; 
                            used_Item_Done();
                                startMushroomTimer = false;
                        }
                    }

                    
                }
                else if (current_Item.Equals("Coin"))
                {
                    if (useForward)
                    {
                        StartCoroutine(UseCoin());
                            current_Item = ""; //1 use only
                            used_Item_Done();
                        }

                    
                }
                else if (current_Item.Equals("ItemStar"))
                {
                    if (useForward)
                    {
                        current_Item = ""; //1 use only
                        used_Item_Done();
                        StartCoroutine(UseStar());

                    }

                }
                else if (current_Item.Equals("Bullet"))
                {
                    if (useForward && !player_script.JUMP_PANEL)
                    {
                            if (!player_script.antiGravity)
                            {
                                current_Item = "";
                                StartCoroutine(UseBullet());
                            }
                            else
                            {
                                if (canUseBulletAntigravity)
                                {
                                    current_Item = "";
                                    StartCoroutine(UseBullet());
                                }
                            }
                       
                    }
                }
                else if (current_Item.Equals("Bobomb-Hold"))
                {
                    if (useForward)
                    {
                        player_script.Driver.SetTrigger("ThrowForward");
                        StartCoroutine(useBobomb(1));
                        used_Item_Done();
                        current_Item = "";
                    }
                    else if (useBackwards)
                    {
                            player_script.Driver.SetTrigger("ThrowBackward");
                            StartCoroutine(useBobomb(-1));
                            used_Item_Done();
                            current_Item = "";
                    }
                }
                else if (current_Item.Equals("BlueShell"))
                {
                    if (useForward)
                    {
                        player_script.Driver.SetTrigger("ThrowForward");
                        StartCoroutine(useBlueShell());
                        used_Item_Done();
                        current_Item = "";
                    }
                }
                else
                {
                    used_Item_Done();
                    for(int i = 0; i < item_gameobjects.Length; i++)
                    {
                        item_gameobjects[i].SetActive(false);
                    }
                } //for now, since we only have green shells working, everything else just turns off when you use the item

                
                
                

            }
        }

        
    }


    void LateUpdate()
    {
        if (!autoIssued) return;
        if (!player_script.hasitem || current_Item != itemBeforeUse || tripleItemCount < ammoBeforeUse ||
            (itemBeforeUse == "GoldenMushroom" && player_script.Boost_time > boostBeforeUse + .05f))
        {
            AutomaticItemsUsed++;
            LastAutomaticItem = itemBeforeUse;
            Debug.Log($"RIVAL ITEM USED: {itemBeforeUse}");
        }
        autoIssued = false;
    }

    IEnumerator Item_Select()
    {
        //random index
        item_index = GetComponent<ItemDistributionManager>().getItemNumber();
        ItemsCollected++;



        your_item.sprite = items_possible[item_index];

        ItemUI.GetComponent<Animator>().SetBool("StartSelecting", true);
        ItemUI.transform.GetChild(0).GetChild(0).GetComponent<Animator>().SetBool("Scroll", true);
        yield return new WaitForSeconds(4);
        item_gameobjects[item_index].SetActive(true); //show the gameobject
        if (item_gameobjects[item_index].tag != "Non-Hold-Item")
        {
            player_script.Driver.SetBool("hasItem", true);
            player_script.has_item_hold = true;
            tripleItemCount = 0;

            if(item_gameobjects[item_index].name == "GoldenMushroom")
            {
                GoldenMushroomTimer = 10f;
            }
        }
        else
        {
            tripleItemCount = 3; //triple item
        }

        current_Item = item_gameobjects[item_index].name;

        PlaySelectsound.Stop();
        Selected.Play();
        item_decided = true;
    }

    //SPAWN FUNCTIONS
    IEnumerator spawnShell(Transform position, int direction) //spawns a green shell when shot
    {

        yield return new WaitForSeconds(0.15f);
        GameObject clone = Instantiate(shell, position.position, position.rotation);
        clone.GetComponent<GreenShell>().who_threw_shell = gameObject.name;

        if (direction == 1) //backwards or forwards -1 and 1 respectively
        {
            clone.GetComponent<GreenShell>().myVelocity = transform.forward.normalized;
            clone.GetComponent<GreenShell>().velocityMagOriginal = 6000;
            clone.GetComponent<GreenShell>().AntiGravity = player_script.antiGravity;

            clone.GetComponent<GreenShell>().lifetime = 0;

            yield return new WaitForSeconds(0.25f);
            item_gameobjects[2].SetActive(false); //hand shell

        }
        
        if (direction == -1)
        {
            clone.GetComponent<GreenShell>().myVelocity = -transform.forward.normalized;
            clone.GetComponent<GreenShell>().velocityMagOriginal = 3500;
            clone.GetComponent<GreenShell>().AntiGravity = player_script.antiGravity;


            
            yield return new WaitForSeconds(0.25f);
            item_gameobjects[2].SetActive(false); //hand shell
            for (int i = 0; i < 75; i++)
            {
                if (!StarPowerUp)
                {
                    player_script.current_face_material = player_script.faces[1]; //look left
                    player_script.SpecialFace = true;
                }
                yield return new WaitForSeconds(0.01f);
            }
            if (!StarPowerUp)
            {
                player_script.current_face_material = player_script.faces[2]; //blink
                player_script.SpecialFace = true;
            }
            yield return new WaitForSeconds(0.1f);
            if (!StarPowerUp)
            {
                player_script.current_face_material = player_script.faces[0];//normal
                player_script.SpecialFace = false;
            }
        }
        
        




    }
    IEnumerator spawnRedShell(Transform position, int direction)
    {

        if(direction == 1)
        {
            yield return new WaitForSeconds(0.15f);
            GameObject clone = Instantiate(redShell, position.position, position.rotation);
            clone.GetComponent<RedShell>().who_threw_shell = gameObject.name;
            clone.GetComponent<RedShell>().AntiGravity = player_script.antiGravity;


            clone.SetActive(true);
            clone.GetComponent<RedShell>().current_node = currentWayPoint; //currentWayPoint
            yield return new WaitForSeconds(0.25f);
            item_gameobjects[4].SetActive(false); //hand shell
        }
        else if(direction == -1)
        {
            yield return new WaitForSeconds(0.15f);
            GameObject clone = Instantiate(redShell, position.position, position.rotation);
            clone.SetActive(false);
            clone.GetComponent<RedShell>().who_threw_shell = gameObject.name;

            clone.GetComponent<RedShell>().enabled = false;
            clone.AddComponent<GreenShell>();
            clone.GetComponent<GreenShell>().lifetime = 0;

            clone.SetActive(true);

            clone.GetComponent<GreenShell>().myVelocity = -transform.forward.normalized;
            clone.GetComponent<GreenShell>().velocityMagOriginal = 3500;
            clone.GetComponent<GreenShell>().AntiGravity = player_script.antiGravity;

            clone.GetComponent<GreenShell>().who_threw_shell = gameObject.name;


            yield return new WaitForSeconds(0.25f);
            item_gameobjects[4].SetActive(false); //hand shell
            for(int i = 0; i < 75; i++)
            {
                if (!StarPowerUp)
                {
                    player_script.SpecialFace = true;
                    player_script.current_face_material = player_script.faces[1]; //make sure it is not changed, by repeating in for loop
                }
                yield return new WaitForSeconds(0.01f);
            }
            if (!StarPowerUp)
            {
                player_script.SpecialFace = true;
                player_script.current_face_material = player_script.faces[2]; //blink
            }
            yield return new WaitForSeconds(0.1f);
            if (!StarPowerUp)
            {
                player_script.SpecialFace = false;
                player_script.current_face_material = player_script.faces[0];//normal
            }
        }
        

    }
    IEnumerator useBobomb(int direction)
    {
        if(direction == 1)
        {
            yield return new WaitForSeconds(0.1f);
            item_gameobjects[item_index].SetActive(false);

            GameObject clone = Instantiate(bobomb, BananaSpawnPos.position, BananaSpawnPos.rotation);
            clone.SetActive(true);
            //clone.GetComponent<Rigidbody>().drag = 10;
            clone.GetComponent<Bobomb>().bomb_thrown(transform.InverseTransformDirection(GetComponent<Rigidbody>().linearVelocity).z * 400);
            clone.GetComponent<AudioSource>().enabled = true;

            for (int i = 0; i < clone.GetComponent<Bobomb>().renderers.Length; i++)
            {
                clone.GetComponent<Bobomb>().renderers[i].enabled = true;
            }
            for (int i = 0; i < clone.GetComponent<Bobomb>().spark.Length; i++)
            {
                clone.GetComponent<Bobomb>().spark[i].SetActive(true);
            }
            clone.GetComponent<Bobomb>().whoThrewBomb = gameObject.name;

        }
        if(direction == -1)
        {
            yield return new WaitForSeconds(0.1f);
            item_gameobjects[item_index].SetActive(false);

            GameObject clone = Instantiate(bobomb, backshellPos.position, BananaSpawnPos.rotation);
            clone.SetActive(true);
            clone.GetComponent<AudioSource>().enabled = true;
            clone.GetComponent<Bobomb>().bounce_count = 4;

            for (int i = 0; i < clone.GetComponent<Bobomb>().renderers.Length; i++)
            {
                clone.GetComponent<Bobomb>().renderers[i].enabled = true;
            }
            for (int i = 0; i < clone.GetComponent<Bobomb>().spark.Length; i++)
            {
                clone.GetComponent<Bobomb>().spark[i].SetActive(true);
            }
            clone.GetComponent<Bobomb>().whoThrewBomb = gameObject.name;

            for (int i = 0; i < 75; i++)
            {
                if (!StarPowerUp)
                {
                    player_script.current_face_material = player_script.faces[1]; //look left
                    player_script.SpecialFace = true;
                }
                yield return new WaitForSeconds(0.01f);
            }
            if (!StarPowerUp)
            {
                player_script.current_face_material = player_script.faces[2]; //blink
                player_script.SpecialFace = true;
            }
            yield return new WaitForSeconds(0.1f);
            if (!StarPowerUp)
            {
                player_script.current_face_material = player_script.faces[0];//normal
                player_script.SpecialFace = false;
            }
        }
    }
    IEnumerator spawnBanana(int direction)
    {
        GameObject clone;
        if(direction == 1)//forward
        {
            yield return new WaitForSeconds(0.1f);
            item_gameobjects[1].SetActive(false);
            clone = Instantiate(banana, BananaSpawnPos.position, BananaSpawnPos.rotation);
            clone.GetComponent<Banana>().Banana_thrown(transform.InverseTransformDirection(GetComponent<Rigidbody>().linearVelocity).z * 200);
            clone.GetComponent<Banana>().SetOwner(gameObject);
        }
        else
        {
            yield return new WaitForSeconds(0.25f);
            clone = Instantiate(banana, backshellPos.position, BananaSpawnPos.rotation);
            clone.GetComponent<Banana>().SetOwner(gameObject);
            if (player_script.Controls.Autonomous)
                Debug.Log($"BANANA DROP {gameObject.name} id={clone.GetComponent<Banana>().GetHashCode()} lap={(GetComponent<TrackProgress>() ? GetComponent<TrackProgress>().CompletedLaps + 1 : 0)} item={current_Item} pos={transform.position.x:F0},{transform.position.z:F0}");
            for (int i = 0; i < 75; i++)
            {
                if (!StarPowerUp)
                {
                    player_script.current_face_material = player_script.faces[1]; //make sure it is not changed, by repeating in for loop
                    player_script.SpecialFace = true;
                }
                yield return new WaitForSeconds(0.01f);
            }
            item_gameobjects[1].SetActive(false);
            if (!StarPowerUp)
            {
                player_script.current_face_material = player_script.faces[2]; //blink
                player_script.SpecialFace = true;
            }
            yield return new WaitForSeconds(0.1f);
            if (!StarPowerUp)
            {
                player_script.current_face_material = player_script.faces[0];//normal
                player_script.SpecialFace = false;
            }

        }


    }
    IEnumerator UseCoin()
    {
        GameObject clone = Instantiate(coin, coinSpawnPos.position, coinSpawnPos.rotation);
        clone.transform.SetParent(transform);
        item_gameobjects[item_index].SetActive(false);
        GetComponent<ScoreCount>().COINCOUNT+=2;

        yield return new WaitForSeconds(0.3f);
        playersounds.effectSounds[9].Play();
        coinSparkle.Play();

    }
    // Shared by the human driver and the PPO racers.
    public const float StarDuration = 7.5f;
    IEnumerator UseStar()
    {
        if (StarPowerUp) yield break;
        var musicObject = CompareTag("Player") ? GameObject.FindGameObjectWithTag("CourseMusic") : null;
        var music = musicObject ? musicObject.GetComponent<AudioSource>() : null;
        var music2 = music && music.transform.parent ? music.transform.parent.GetComponent<AudioSource>() : null;
        var starMusicObject = CompareTag("Player") ? GameObject.Find("StarMusic") : null;
        var starMusic = starMusicObject ? starMusicObject.GetComponent<AudioSource>() : null;
        float volume = music ? music.volume : 0;
        float volume2 = music2 ? music2.volume : 0;
        if (item_index >= 0 && item_index < item_gameobjects.Length && item_gameobjects[item_index])
            item_gameobjects[item_index].SetActive(false);
        StarPowerUp = true;
        try
        {
            foreach (var renderer in playerRenderers)
                if (renderer) renderer.sharedMaterial = starMat;
            if (music) music.volume = 0;
            if (music2) music2.volume = 0;
            if (starMusic) starMusic.Play();
            if (starPS)
                foreach (var particles in starPS.GetComponentsInChildren<ParticleSystem>())
                    particles.Play();
            if (playersounds && playersounds.MarioStarSounds != null && playersounds.MarioStarSounds.Length > 0)
            {
                int index = Mathf.Clamp(playersounds.star_count_sound, 0, playersounds.MarioStarSounds.Length - 1);
                if (playersounds.MarioStarSounds[index]) playersounds.MarioStarSounds[index].Play();
                playersounds.star_count_sound = (index + 1) % playersounds.MarioStarSounds.Length;
            }
            yield return new WaitForSeconds(StarDuration);
        }
        finally
        {
            // Gameplay must expire even when an optional sound or visual is missing.
            StarPowerUp = false;
            if (music) music.volume = volume;
            if (music2) music2.volume = volume2;
            if (starMusic) starMusic.Stop();
            for (int i = 0; i < playerRenderers.Length && i < normalMaterials.Length; i++)
                if (playerRenderers[i]) playerRenderers[i].sharedMaterial = normalMaterials[i];
            if (starPS)
                foreach (var particles in starPS.GetComponentsInChildren<ParticleSystem>())
                    particles.Stop();
        }
    }
    IEnumerator UseBullet()
    {
        item_gameobjects[item_index].SetActive(false);
        isBullet = true;
        bulletPlayer.SetActive(true);
        for(int i = 0; i < playerRenderers.Length; i++)
        {
            playerRenderers[i].enabled = false;
        }
        player_script.drifting = false;
        playersounds.effectSounds[0].Stop(); //drifting  noise
        playersounds.effectSounds[1].Stop(); //drifting spark noise
        player_script.Boost_time = 0;
        playersounds.BulletSounds[1].Play();
        playersounds.BulletSounds[0].Play();

        yield return new WaitForSeconds(11);
        used_Item_Done();


        isBullet = false;
        bulletPlayer.SetActive(false);
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            playerRenderers[i].enabled = true;
        }
        player_script.currentspeed = 70;
        playersounds.BulletSounds[2].Play();
        playersounds.BulletSounds[0].Stop();


    }

    IEnumerator useBlueShell()
    {
        yield return new WaitForSeconds(0.15f);
        GameObject clone = Instantiate(BlueShell, shellSpawnPos.position, shellSpawnPos.transform.rotation);
        clone.SetActive(true);
        clone.GetComponent<BlueShell>().current_node = currentWayPoint;
        clone.GetComponent<BlueShell>().AntiGravity = player_script.antiGravity;
        item_gameobjects[item_index].SetActive(false); //hand shell
        clone.GetComponent<BlueShell>().who_threw_shell = gameObject.name;
    }



    public void used_Item_Done() //resets the ui and bools
    {
        player_script.hasitem = false;
        player_script.has_item_hold = false;
        item_decided = false;
        start_select = false;
        ItemUI.GetComponent<Animator>().SetBool("StartSelecting", false);
        player_script.Driver.SetBool("hasItem", false);
        ItemUI.transform.GetChild(0).GetChild(0).GetComponent<Animator>().SetBool("Scroll", false);
    }
    public int wayPointSystemCurrent()
    {
        return currentWayPoint;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (path1.GetChild(currentWayPoint) == other.transform  || path2.GetChild(currentWayPoint) == other.transform)
        {
            if (currentWayPoint == path.childCount - 1) //if last node, set the next node to first
            {
                currentWayPoint = 0;
            }
            else
            {
                currentWayPoint++;
            }

        }
    }
    private void OnCollisionEnter(Collision collision)
    {
        /*
        string name = collision.gameObject.name;
        for(int i = 0; i < 3; i++)
        {
            if(item_gameobjects[7].transform.GetChild(i).name == name)
            {
                Physics.IgnoreCollision(collision.collider, transform.GetComponent<SphereCollider>());
            }
        }
        */
    }


    private void OnTriggerStay(Collider other)
    {
        if (other.gameObject.name.Equals("ItemPathColliderPath1"))
        {
            path = path1;
        }
        if (other.gameObject.name.Equals("ItemPathColliderPath2"))
        {
            path = path2;
        }
    }
}


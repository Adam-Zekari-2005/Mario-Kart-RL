using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Banana : MonoBehaviour
{
    [HideInInspector]
    public Rigidbody rb;

    public float throwForceUp;
    public float throwForceForward;

    public float lifetime;

    [HideInInspector]
    public string whoThrewBanana;
    GameObject owner;
    Collider[] ownerColliders, hazardColliders;
    bool ownerProtected;
    public bool CanHit(GameObject kart) => !(ownerProtected && owner == kart) && lifetime > (owner ? .05f : .2f);

    // Start is called before the first frame update
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    // Spawn protection lasts only until the thrower has cleared the object.
    // The thrower remains vulnerable to the same banana on a later lap.
    public void SetOwner(GameObject thrower)
    {
        owner = thrower;
        whoThrewBanana = thrower.name;
        lifetime = 0;
        ownerColliders = thrower.GetComponentsInChildren<Collider>();
        hazardColliders = GetComponentsInChildren<Collider>();
        ownerProtected = true;
        SetOwnerCollisions(true);
    }
    void SetOwnerCollisions(bool ignore)
    {
        if (ownerColliders == null || hazardColliders == null) return;
        foreach (var own in ownerColliders)
            foreach (var hazard in hazardColliders)
                if (own && hazard && own != hazard) Physics.IgnoreCollision(own, hazard, ignore);
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        Move();
        lifetime += Time.deltaTime;
        if (ownerProtected && lifetime >= .75f && (!owner || (owner.transform.position-transform.position).sqrMagnitude > 25))
        { SetOwnerCollisions(false); ownerProtected = false; }
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision.gameObject.tag != "fence")
        {
            groundNormalRotation();

            rb.linearVelocity = Vector3.zero;
            GetComponent<Animator>().SetTrigger("LandGround");
        }
    }

    public void Move()
    {
        rb.AddRelativeForce(Vector3.down * 10000 * Time.deltaTime, ForceMode.Acceleration);

    }

    public void Banana_thrown(float extraForward){
        //throwForceUp = Mathf.SmoothStep(throwForceUp, -50000, 8 * Time.deltaTime);
        rb.AddForce(transform.up * throwForceUp * Time.deltaTime, ForceMode.Impulse);
        rb.AddForce(-transform.forward * (throwForceForward + extraForward) * Time.deltaTime, ForceMode.Impulse);
    }


    void groundNormalRotation()
    {
        //ground normal rotation
        Ray ground = new Ray(transform.position, transform.InverseTransformDirection(Vector3.down));
        RaycastHit hit;
        if (Physics.Raycast(ground, out hit, 10))
        {
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.FromToRotation(transform.up * 2, hit.normal) * transform.rotation, 9f * Time.deltaTime);
        }
    }
}

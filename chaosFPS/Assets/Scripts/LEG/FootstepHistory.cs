using System.Collections.Generic;
using UnityEngine;
using Dropecho;

[RequireComponent(typeof(FootstepEmitter))]
public class FootstepHistory : MonoBehaviour
{
    [SerializeField, Min(0.1f)]
    private float lifetime = 6f;

    public struct Footprint
    {
        public Vector3 position;
        public float expireTime;
    }

    private readonly List<Footprint> footprints =
        new List<Footprint>();

    public IReadOnlyList<Footprint> Footprints => footprints;

    private FootstepEmitter emitter;

    private void Awake()
    {
        emitter = GetComponent<FootstepEmitter>();
    }

    private void OnEnable()
    {
        emitter.FootstepCreated += AddFootprint;
    }

    private void OnDisable()
    {
        emitter.FootstepCreated -= AddFootprint;
        footprints.Clear();
    }

    private void AddFootprint(FootStepEvent step)
    {
        footprints.Add(new Footprint
        {
            position = step.position,
            expireTime = Time.time + lifetime
        });
    }

    private void Update()
    {
        footprints.RemoveAll(
            footprint => Time.time >= footprint.expireTime
        );
    }

    public void ConsumeAt(int index)
    {
        footprints.RemoveAt(index);
    }
}
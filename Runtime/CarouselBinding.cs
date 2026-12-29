using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;
using DC = GHPC.Equipment.DestructibleComponent;
using Rack = GHPC.Weapons.AmmoRack;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        // Signed ID = projectile (-) or paired propellant (+). The first
        // 24 travel with the carousel, 8 stay on the hull and 6 in the bustle.
        static int[] Pairs(int first,int count)=>Enumerable.Range(first,count).SelectMany(i=>new[]{-i,i}).ToArray();
        internal static readonly int[][] PartsByRack={Pairs(1,24),Pairs(25,3),Pairs(28,3),Pairs(31,2),Pairs(33,6)};
        static string ArtName(int id)
        {
            int n=Math.Abs(id);
            // The authored pick-up point is C13 (aft). Clockwise slot
            // indices advance by -15 degrees, so the next slot to bring
            // to the same point is the previous authored pair.
            if(n<=MagazinePlan.ReadyCapacity)n=(13-n+24)%24+1;
            bool round=id<0;
            return n<=24?"ammo_"+(round?"turret_":"body_")+n.ToString("00")+"_xray":
                (n<=32?"reserve_":"spare_bustle_")+(round?"round_":"case_")+(n<=32?n-24:n-32).ToString("00")+"_xray";
        }
        readonly List<Seat> seats = new List<Seat>(38);
        MainMagazine magazine;
        Transform hub;
        Quaternion rest;
        AmmoCarousel drive;
        float lastAngle = float.NaN;

        void PrepareCarousel()
        {
            drive=magazine.Gun.Feed.Carousel;
            var node=view.Rig["bone_autoloader_carousel"];
            hub=node.joint;
            rest=node.rest;
            Spin();
        }
        void Spin()
        {
            if (!drive || !drive.RotationTransform || !hub)
                return;
            float angle = drive.RotationTransform.localEulerAngles.y;
            if (angle == lastAngle)
                return;
            hub.localRotation = rest * Quaternion.Euler(0, angle, 0);
            lastAngle = angle;
        }

        sealed class Seat
        {
            internal Rack rack;
            internal int index;
            internal Channel round, charge;
            internal MeshRenderer body, bag;
            AmmoStoredVisual current;
            bool initialized;
            internal Vector3 roundCenter, chargeCenter;
            // In GHPC a cluster tests distance between the FlammableItems, not
            // just between their colliders. Keep the inert, masked model roots
            // in their own slots and put the live fire sources at OUR centers.
            static void Follow(Channel ch, Transform root, MeshRenderer art, Vector3 center)
            {
                var item = ch.target;
                if (!item || !root)
                    return;
                // A freshly restowed component sets its own collider in Start.
                // Restore this slot's collision reference once that has happened.
                if (item.ComponentCollision != ch.hit)
                    item.ComponentCollision = ch.hit;
                Vector3 delta = art.transform.TransformPoint(center) - item.transform.position;
                if (delta.sqrMagnitude > 1e-8f)
                    root.position += delta;
            }
            internal void Align()
            {
                if (!current)
                    return;
                Follow(round, current.transform, body, roundCenter);
                Follow(charge, current.ChargeVisual, bag, chargeCenter);
            }
            // The global inspection switch owns enabled. Slot occupancy is
            // independent, so entering X-ray cannot reveal empty cassettes.
            internal void Occupancy(bool occupied)
            {
                body.forceRenderingOff = bag.forceRenderingOff = !occupied;
            }
            internal void Bind()
            {
                if (!rack)
                    return;
                var slot = rack.VisualSlots[index];
                AmmoStoredVisual next = null;
                for (int i = 0; slot && i < slot.childCount; i++)
                {
                    var v = slot.GetChild(i).GetComponent<AmmoStoredVisual>();
                    if (v && !v.Hidden && v.AmmoType != null && v.ChargeVisual)
                    {
                        next = v;
                        break;
                    }
                }
                if (initialized && ReferenceEquals(current, next))
                    return;
                current = next;
                initialized = true;
                DC projectile = null, propellant = null;
                if (next)
                {
                    projectile = next.GetComponentInChildren<DC>(true);
                    propellant = next.ChargeVisual.GetComponentInChildren<DC>(true);
                    if (!projectile || !propellant || projectile == propellant)
                        throw new InvalidDataException("Unpaired Object-195 round in " + rack.name + " #" + index);
                }
                round.Connect(projectile);
                charge.Connect(propellant);
                Occupancy(next != null);
                Align();
            }
        }
        bool reviewing;
        void Review(LoadoutSnapshot pose)
        {
            // A saved review can come from an older rack layout. Missing
            // entries are empty, never index them using a different capacity.
            Stow();
            var rows = pose.AllVisibleRounds;
            int k = 0;
            for (int r = 0; r < PartsByRack.Length; r++)
            {
                var row = r < rows.Length ? rows[r] : null;
                for (int i = 0; i < PartsByRack[r].Length / 2; i++)
                {
                    var s = seats[k++];
                    s.Occupancy(row != null && i < row.Length && row[i].AmmoVisualModel != null);
                }
            }
            reviewing = true;
        }
        void EndReview()
        {
            if (!reviewing || GHPC.AarController.InAar)
                return;
            foreach (var seat in seats)
                seat.Occupancy(seat.round.target != null);
            reviewing = false;
        }
        void BindSeats()
        {
            PrepareCarousel();
            var parts = PartsByRack.SelectMany(a => a);
            if (parts.Distinct().Count() != 76 || parts.Count() != 76)
                throw new InvalidDataException("Duplicate Object-195 cassette part");
            for (int r = 0; r < PartsByRack.Length; r++)
            {
                var rack = magazine.Racks[r];
                int[] ids = PartsByRack[r];
                if (rack.VisualSlots.Count * 2 != ids.Length)
                    throw new InvalidDataException(rack.name);
                for (int i = 0; i < ids.Length / 2; i++)
                {
                    var body = view.InteriorArt[ArtName(ids[2 * i])];
                    var bag = view.InteriorArt[ArtName(ids[2 * i + 1])];
                    if(!body||!bag||body.transform.parent!=bag.transform.parent)
                        throw new InvalidDataException("Unpaired cassette "+i);
                    var seat = new Seat
                    {
                        rack = rack,
                        index = i,
                        round = MeshZone(body, true),
                        charge = MeshZone(bag, true),
                        roundCenter = body.sharedMesh.bounds.center,
                        chargeCenter = bag.sharedMesh.bounds.center,
                        body = body.GetComponent<MeshRenderer>(),
                        bag = bag.GetComponent<MeshRenderer>()
                    };
                    seats.Add(seat);
                    seat.Bind();
                }
                rack.AmmoSetupChanged += StockChanged;
            }
            magazine.Review += Review;
        }
        void StockChanged()
        {
            // Update on the same inventory event as GHPC. This also covers
            // restow, ignition, empty loads and losing a selected cassette.
            foreach (var seat in seats)
                seat.Bind();
        }
        void ReleaseSeats()
        {
            if (magazine)
                magazine.Review -= Review;
            if (magazine && magazine.Racks != null)
                foreach (var rack in magazine.Racks)
                    if (rack)
                        rack.AmmoSetupChanged -= StockChanged;
            seats.Clear();
        }
    }
}

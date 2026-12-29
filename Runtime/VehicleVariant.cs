namespace Kare.Object195
{
    internal sealed class VehicleVariant
    {
        internal static readonly VehicleVariant One = new VehicleVariant();
        internal static readonly VehicleVariant[] All = { One };
        internal readonly string Key="Object-195", Display="Object-195", Template="T72M1", Reactive="kontakt";
        internal readonly int MeshCount=411, JointCount=212, InteriorCount=210, CompositeCount=22, InsertCount=48;
        internal readonly float BayX=1185.6f, BayZ=1649.6f;
        internal static VehicleVariant Find(string key)=>key==One.Key ? One : null;
    }
}

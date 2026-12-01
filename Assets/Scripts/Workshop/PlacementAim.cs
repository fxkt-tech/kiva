namespace Kiva.Workshop
{
    public struct PlacementAim
    {
        public SurfaceMount mount;
        public string reason;
        public bool Valid => mount.face && reason == null;
    }
}

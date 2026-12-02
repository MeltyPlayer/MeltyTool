namespace fin.image.io.tile;

public sealed class UpsideDownPixelIndexer(IPixelIndexer impl, int height)
    : IPixelIndexer {
  public void GetPixelCoordinates(int index, out int x, out int y) {
    impl.GetPixelCoordinates(index, out x, out y);
    y = height - 1 - y;
  }
}
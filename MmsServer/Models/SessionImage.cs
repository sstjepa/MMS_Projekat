namespace MmsServer.Models
{
    public class SessionImage
    {
        public byte[] RgbPixels { get; set; } = [];
        public int Width { get; set; }
        public int Height { get; set; }

        public List<byte[]> UndoStack { get; set; } = new List<byte[]>();
        public List<byte[]> RedoStack { get; set; } = new List<byte[]>();

        public void SaveStateForUndo()
        {
            byte[] stateCopy = new byte[RgbPixels.Length];
            System.Array.Copy(RgbPixels, stateCopy, RgbPixels.Length);

            UndoStack.Add(stateCopy);

            if (UndoStack.Count > 3)
            {
                UndoStack.RemoveAt(0);
            }

            RedoStack.Clear();
        }

        public bool Undo()
        {
            if (UndoStack.Count == 0) return false;

            byte[] currentState = new byte[RgbPixels.Length];
            System.Array.Copy(RgbPixels, currentState, RgbPixels.Length);
            RedoStack.Add(currentState);

            int lastIndex = UndoStack.Count - 1;
            RgbPixels = UndoStack[lastIndex];
            UndoStack.RemoveAt(lastIndex);

            return true;
        }

        public bool Redo()
        {
            if (RedoStack.Count == 0) return false;

            byte[] currentState = new byte[RgbPixels.Length];
            System.Array.Copy(RgbPixels, currentState, RgbPixels.Length);
            UndoStack.Add(currentState);

            int lastIndex = RedoStack.Count - 1;
            RgbPixels = RedoStack[lastIndex];
            RedoStack.RemoveAt(lastIndex);

            return true;
        }
    }
}
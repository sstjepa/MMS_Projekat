namespace MmsServer.Models
{
    public class SessionImage
    {
        public byte[] RgbPixels { get; set; } = [];
        public int Width { get; set; }
        public int Height { get; set; }

        // Za Undo/Redo - max 3 operacije unazad
        public List<byte[]> UndoStack { get; set; } = new List<byte[]>();
        public List<byte[]> RedoStack { get; set; } = new List<byte[]>();

        public void SaveStateForUndo()
        {
            // Čuvamo kopiju trenutnih piksela
            byte[] stateCopy = new byte[RgbPixels.Length];
            System.Array.Copy(RgbPixels, stateCopy, RgbPixels.Length);
            
            UndoStack.Add(stateCopy);
            
            // Limitiramo na max 3 undo stanja
            if (UndoStack.Count > 3)
            {
                UndoStack.RemoveAt(0);
            }

            // Svaka nova operacija poništava Redo stog
            RedoStack.Clear();
        }

        public bool Undo()
        {
            if (UndoStack.Count == 0) return false;

            // Prebacujemo trenutno stanje u Redo
            byte[] currentState = new byte[RgbPixels.Length];
            System.Array.Copy(RgbPixels, currentState, RgbPixels.Length);
            RedoStack.Add(currentState);

            // Uzimamo sa vrha Undo stoga
            int lastIndex = UndoStack.Count - 1;
            RgbPixels = UndoStack[lastIndex];
            UndoStack.RemoveAt(lastIndex);

            return true;
        }

        public bool Redo()
        {
            if (RedoStack.Count == 0) return false;

            // Prebacujemo trenutno stanje nazad u Undo (ali ne brišemo ceo Redo)
            byte[] currentState = new byte[RgbPixels.Length];
            System.Array.Copy(RgbPixels, currentState, RgbPixels.Length);
            UndoStack.Add(currentState);

            // Uzimamo sa vrha Redo stoga
            int lastIndex = RedoStack.Count - 1;
            RgbPixels = RedoStack[lastIndex];
            RedoStack.RemoveAt(lastIndex);

            return true;
        }
    }
}
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace EQX.Core.Units
{
    public class Tray<TECellStatus> : INotifyPropertyChanged, ITray<TECellStatus> where TECellStatus : Enum
    {
        #region Properties
        public TECellStatus this[uint index]
        {
            get
            {
                return Cells.First(c => c.Id == index).Status;
            }
            set
            {
                Cells.First(c => c.Id == index).Status = value;
            }
        }

        public string Name { get; }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string PropertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(PropertyName));
        }
        public int Rows
        {
            get => rows;
            set
            {
                rows = value;
                OnPropertyChanged(nameof(Rows));
            }
        }

        public int Columns
        {
            get => cols;
            set
            {
                cols = value;
                OnPropertyChanged(nameof(Columns));
            }
        }
        public ETrayOrientation Orientation
        {
            get => orientation;
            set
            {
                if (orientation == value) return;
                orientation = value;
                OnPropertyChanged(nameof(Orientation));
            }
        }

        public ETrayRotation TrayRotation
        {
            get => trayRotation;
            set
            {
                if (trayRotation == value) return;
                trayRotation = value;
                OnPropertyChanged(nameof(TrayRotation));
            }
        }

        public IList<ITrayCell<TECellStatus>> Cells { get; set; }
        #endregion

        #region Constructor(s)
        public Tray(string name)
        {
            Name = name;
        }
        #endregion

        #region Public methods
        public int GetFirstIndex(TECellStatus status)
        {
            if (Cells.Any(c => c.Status.Equals(status)) == false) return -1;

            int index = Cells.OrderBy(c => c.Id).First(c => c.Status.Equals(status)).Id;

            return index;
        }

        public int GetColumn(int index)
        {
            if (index == -1) return -1;

            int indexInList = Cells.ToList().FindIndex(c => c.Id == index);

            return indexInList % Columns + 1;
        }

        public int GetFirstColumn(TECellStatus status)
        {
            if (Cells.Any(c => c.Status.Equals(status)) == false) return -1;

            int index = Cells.OrderBy(c => c.Id).First(c => c.Status.Equals(status)).Id;

            return GetColumn(index);
        }

        public int GetRow(int index)
        {
            if (index == -1) return -1;

            int indexInList = Cells.ToList().FindIndex(c => c.Id == index);

            return indexInList / Columns + 1;
        }

        public int GetFirstRow(TECellStatus status)
        {
            if (Cells.Any(c => c.Status.Equals(status)) == false) return -1;

            int index = Cells.OrderBy(c => c.Id).First(c => c.Status.Equals(status)).Id;

            return GetRow(index);
        }

        public void GenerateCells()
        {
            Cells = new ObservableCollection<ITrayCell<TECellStatus>>();
            switch (Orientation)
            {
                case ETrayOrientation.TopLeft:
                    for (int r = 1; r <= Rows; r++)
                    {
                        for (int c = 1; c <= Columns; c++)
                        {
                            Cells.Add(new TrayCell<TECellStatus>((uint)(Columns * (r - 1) + c)));
                        }
                    }
                    break;
                case ETrayOrientation.TopRight:
                    for (int r = 1; r <= Rows; r++)
                    {
                        for (int c = Columns; c >= 1; c--)
                        {
                            Cells.Add(new TrayCell<TECellStatus>((uint)(Columns * (r - 1) + c)));
                        }
                    }
                    break;
                case ETrayOrientation.BottomLeft:
                    for (int r = Rows; r >= 1; r--)
                    {
                        for (int c = 1; c <= Columns; c++)
                        {
                            Cells.Add(new TrayCell<TECellStatus>((uint)(Columns * (r - 1) + c)));
                        }
                    }
                    break;
                case ETrayOrientation.BottomRight:
                    for (int r = Rows; r >= 1; r--)
                    {
                        for (int c = Columns; c >= 1; c--)
                        {
                            Cells.Add(new TrayCell<TECellStatus>((uint)(Columns * (r - 1) + c)));
                        }
                    }
                    break;
                default:
                    break;
            }
            OnPropertyChanged(nameof(Cells));
        }

        public void GenerateCellsByRotation()
        {
            Cells = new ObservableCollection<ITrayCell<TECellStatus>>();

            bool fromBottom = Orientation is ETrayOrientation.BottomLeft or ETrayOrientation.BottomRight;
            bool fromRight = Orientation is ETrayOrientation.TopRight or ETrayOrientation.BottomRight;

            // Cells list keeps the physical layout (top-left to bottom-right, row by row),
            // so GetRow / GetColumn stay physical. Only the Id (work order) follows Orientation and TrayRotation.
            for (int r = 1; r <= Rows; r++)
            {
                for (int c = 1; c <= Columns; c++)
                {
                    // Row / column counted from the start corner
                    int row = fromBottom ? Rows - r + 1 : r;
                    int col = fromRight ? Columns - c + 1 : c;

                    int id = TrayRotation == ETrayRotation.Vertical
                        ? Rows * (col - 1) + row
                        : Columns * (row - 1) + col;

                    Cells.Add(new TrayCell<TECellStatus>((uint)id));
                }
            }
            OnPropertyChanged(nameof(Cells));
        }

        public void SetAllCell(TECellStatus status)
        {
            Cells.ToList().ForEach(c => c.Status = status);
        }
        #endregion

        #region Privates
        private int rows;
        private int cols;
        private ETrayOrientation orientation;
        private ETrayRotation trayRotation;
        #endregion
    }
}

using C3APLibrary.Variables;
using System.Text.Json;
using static C3AP_Client.Form1;
using static C3APLibrary.Checks.GameCheck;
using static C3APLibrary.LevelData;

namespace C3AP_Client
{
    public partial class Tracker : Form
    {
        private string logFilePath = RoomSeed + "_items.c3apsave";
        private bool _dragging = false;
        private Point _start_point = new Point(0, 0);
        public Tracker()
        {
            InitializeComponent();
        }

        private void onMouseDown(object sender, MouseEventArgs e)
        {
            _dragging = true;
            _start_point = new Point(e.X, e.Y);
        }
        private void onMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragging)
            {
                Point p = PointToScreen(e.Location);
                Location = new Point(p.X - this._start_point.X, p.Y - this._start_point.Y);
            }
        }
        private void onMouseRelease(object sender, MouseEventArgs e)
        {
            _dragging = false;
        }

        private void hideForm(object sender, EventArgs e)
        {
            this.Hide();
        }

        private void update_Tick(object sender, EventArgs e)
        {
            updateCrystalImage();
        }

        private void updateCrystalImage()
        {
            for (int i = 1; i <= 25; i++)
            {
                Control[] matches = this.Controls.Find("crystal_lvl" + i, searchAllChildren: true);
                PictureBox crystalPB = matches.FirstOrDefault() as PictureBox;

                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.LevelNumber == i);
                if(APManager.IsConnected)
                {
                    bool isLocationChecked = APManager.Session.Items.AllItemsReceived.Any(item => item.ItemId == level.Crystal.LevelAPItemId);

                    if (isLocationChecked && isLevelCyrstalSaved(i))
                    {
                        if (crystalPB != null)
                        {
                            crystalPB.Image = Properties.Resources.crystal_checked;
                        }
                    }
                    else if (isLocationChecked) 
                    {
                        if (crystalPB != null)
                        {
                            crystalPB.Image = Properties.Resources.crystal_apchecked;
                        }
                    }
                    else if (isLevelCyrstalSaved(i))
                    {


                        if (crystalPB != null)
                        {
                            crystalPB.Image = Properties.Resources.crystal;
                        }
                    }
                }

            }

            for (int i = 1; i <= 32; i++)
            {
                Control[] matches = this.Controls.Find("cleargembox_lvl" + i, searchAllChildren: true);
                PictureBox crystalPB = matches.FirstOrDefault() as PictureBox;

                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.LevelNumber == i);
                if (level == null)
                    continue; // oder return; je nachdem, ob du in einer Schleife bist

                if (APManager.IsConnected && level.ClearGemBox != null)
                {
                    bool isLocationChecked = APManager.Session.Items.AllItemsReceived.Any(item => item.ItemId == level.ClearGemBox.LevelAPItemId);

                    if (isLocationChecked && isLevelClearGemBoxSaved(i))
                    {
                        if (crystalPB != null)
                            crystalPB.Image = Properties.Resources.cleargem_checked;
                    }
                    else if (isLocationChecked)
                    {
                        if (crystalPB != null)
                            crystalPB.Image = Properties.Resources.cleargem_apchecked;
                    }
                    else if (isLevelClearGemBoxSaved(i))
                    {
                        if (crystalPB != null)
                            crystalPB.Image = Properties.Resources.cleargem;
                    }
                }
            }

            for (int i = 1; i <= 32; i++)
            {
                Control[] matches = this.Controls.Find("cleargem_lvl" + i, searchAllChildren: true);
                PictureBox crystalPB = matches.FirstOrDefault() as PictureBox;

                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.LevelNumber == i);
                if (level == null)
                    continue; // oder return; je nachdem, ob du in einer Schleife bist

                if (APManager.IsConnected && level.ClearGem != null)
                {
                    bool isLocationChecked = APManager.Session.Items.AllItemsReceived.Any(item => item.ItemId == level.ClearGem.LevelAPItemId);

                    if (isLocationChecked && isLevelClearGemSaved(i))
                    {
                        if (crystalPB != null)
                            crystalPB.Image = Properties.Resources.cleargem_checked;
                    }
                    else if (isLocationChecked)
                    {
                        if (crystalPB != null)
                            crystalPB.Image = Properties.Resources.cleargem_apchecked;
                    }
                    else if (isLevelClearGemSaved(i))
                    {
                        if (crystalPB != null)
                            crystalPB.Image = Properties.Resources.cleargem;
                    }
                }
            }

            if (isLevelColoredGemSaved(7)) { yellowgem.Image = Properties.Resources.yelllowgem;}
            if (isLevelColoredGemSaved(12)) { redgem.Image = Properties.Resources.redgem; }
            if (isLevelColoredGemSaved(13)) { purplegem.Image = Properties.Resources.purplegem; }
            if (isLevelColoredGemSaved(20)) { bluegem.Image = Properties.Resources.bluegem; }
            if (isLevelColoredGemSaved(23)) { greengem.Image = Properties.Resources.greengem; }

        }

        private void Tracker_Load(object sender, EventArgs e)
        {
            
        }
    }
}

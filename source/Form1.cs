using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Packets;
using C3APLibrary.Checks;
using C3APLibrary.Variables;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using static C3APLibrary.APClient;
using static C3APLibrary.Checks.Checks;
using static C3APLibrary.Checks.GameCheck;
using static C3APLibrary.Helpers.NativeMethods;
using static C3APLibrary.Hook.Hook;
using static C3APLibrary.LevelData;
using static C3APLibrary.HookManager;
using static C3APLibrary.RamAddresses;
//using static C3APLibrary.CrashData;
//using static C3AP_Client.CrashDeathLink;
using static C3APLibrary.ReceiveItems;
using static C3APLibrary.Variables.GlobalVariables;
using static System.Collections.Specialized.BitVector32;
using Timer = System.Windows.Forms.Timer;

namespace C3AP_Client
{
    public partial class Form1 : Form
    {
        private bool _dragging = false;
        private Point _start_point = new Point(0, 0);
        Form tracker = new Tracker();
        private bool isTracker = false;
        public static string RoomSeed;

        // Entspricht exakt der m_end_address = 0x200000 (2 MB PS1-RAM) aus der DuckStation-Header-Datei
        const long PS1_RAM_SIZE = 0x200000;

        private int selectedBTN = 0;
        private bool isCollapsed = true;
        private Timer menuAni = new Timer();
        private ItemPopup itemPopup = new ItemPopup();

        private long currentGoalSetting;

        private Timer checkTimer = new Timer();

        public Form1()
        {
            InitializeComponent();
            menuAni.Interval = 5;
            menuAni.Tick += new EventHandler(menuAnimation);

            checkTimer.Interval = 100;
            checkTimer.Tick += new EventHandler(checkTrigger);
            checkTimer.Enabled = false;
        }

        private void menuAnimation(object sender, EventArgs e)
        {
            if (isCollapsed)
            {
                panelSettings.Width += 10;
                if (panelSettings.Width >= 290)
                {
                    panelSettings.Width = 290;
                    isCollapsed = false;
                    menuAni.Stop();
                }
            }
            else
            {
                panelSettings.Width -= 10;
                if (panelSettings.Width <= 0)
                {
                    panelSettings.Width = 0;
                    isCollapsed = true;
                    menuAni.Stop();
                }
            }
        }

        private void checkTrigger(object sender, EventArgs e)
        {

        }

        private void Form1_Load(object sender, EventArgs e)
        {
            IntPtr process = GetProcess();
            ramBase = FindRamBySignature(process);
            GetRegion(ramBase, process);

            duckPath.Text = "Duckstation Path: " + Properties.Settings.Default.duckPath;
            gamePath.Text = "Game Path: " + Properties.Settings.Default.gamePath;

            if (Properties.Settings.Default.duckPath != "") { duckFilePath.Text = Properties.Settings.Default.duckPath; }
            else
            {
                /*if (Properties.Settings.Default.gamePath == "" && searchDucktationFile())
                {
                    searchGameFile();
                }*/
            }

            if (Properties.Settings.Default.gamePath != "") { gameFilePath.Text = Properties.Settings.Default.gamePath; }
            duckAutoStart.Checked = Properties.Settings.Default.autoStart;

            hostName.Text = Properties.Settings.Default.hostName;
            slotName.Text = Properties.Settings.Default.slotName;
            password.Text = Properties.Settings.Default.hostPass;

            if (autologin.Checked) { }

            panel_Log.Location = new Point(0, 0);
            panel_Hints.Location = new Point(0, 0);
            panel_ReceivedItems.Location = new Point(0, 0);
            panel_gamestats.Location = new Point(0, 0);
            panel_Hints.Visible = false;
            panel_ReceivedItems.Visible = false;
            panel_gamestats.Visible = false;

            if (isProcessRunning().Length != 0) { isProcess = true; } else { isProcess = false; }

            if (isProcess == false)
            {
                ClientMessageBox.Show("Please start Duckstation and the Game first!");
                Application.Exit();
                /*if (Properties.Settings.Default.autoStart == true)
                {
                    if (Properties.Settings.Default.duckPath != "" && Properties.Settings.Default.gamePath != "")
                    {
                        startDucktation(Properties.Settings.Default.duckPath, Properties.Settings.Default.gamePath);
                    }
                }*/
            }
            else 
            {
                if(CurrentLevel.levelID == 0x3c || CurrentLevel.levelID == 0x02) 
                {
                    
                }
            }
        }

        private void btnSend_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(commandBox.Text) && APManager.IsConnected)
            {
                string message = commandBox.Text;

                if(message != "") 
                {
                    //APManager.Session.Socket.SendPacket(new SayPacket() { Text = message });
                    APManager.Session.Say(message);
                    //MessageBox.Show(APManager.Session.Hints.);
                    MessageBox.Show(APManager.Session.MessageLog.ToString());
                    commandBox.Clear();
                }
                
            }
        }


        private void con_btn_Click(object sender, EventArgs e)
        {
            if (hostName.Text != "")
            {
                if (slotName.Text != "")
                {
                    bool login = loginIntoAP(hostName.Text, slotName.Text, password.Text);

                    if (login)
                    {
                        ClientMessageBox.Show("Connected to the AP-Server!", "Connected");

                        if (allowHook())
                        {
                            setPauseHook();
                            GlobalVariables.isHook = isHook();
                            setJumpHook();
                        }

                        for (int i = 0; i < APManager.Session.Items.AllItemsReceived.Count; i++)
                        {
                            var Item = APManager.Session.Items.AllItemsReceived[i];
                            string senderName = APManager.Session.Players.GetPlayerName(Item.Player);
                            SaveItemToJson(Item.ItemId, slotName.Text, Item.ItemName, senderName, Item.LocationName, Item.Flags);
                        }

                        LoadItemsFromJson();
                        alreadyReceivedItems();

                        if (isDeathLink)
                        {
                            //deathLinkService = APManager.Session.CreateDeathLinkService();
                            //deathLinkService.EnableDeathLink();
                            //deathLinkService.OnDeathLinkReceived += HandleDeathLink;
                        }
                        APManager.Session.MessageLog.OnMessageReceived += MessageLog_OnMessageReceived;

                        APManager.Session.Items.ItemReceived += (receivedItemsHelper) =>
                        {
                            var nextItem = APManager.Session.Items.AllItemsReceived.Last();
                            long itemId = nextItem.ItemId;
                            ItemFlags flags = nextItem.Flags;

                            string itemName = APManager.Session.Items.GetItemName(itemId);

                            int senderPlayerId = nextItem.Player;
                            string locationName = nextItem.LocationName;

                            string senderName = APManager.Session.Players.GetPlayerName(senderPlayerId);

                            OnItemReceived(itemId);

                            AppendColoredLog(slotName.Text, itemName, flags, senderName, locationName);

                            receivePopUp(itemName, itemId);

                            AppendReceivedItemBox(itemName);

                            SaveItemToJson(itemId, slotName.Text, itemName, senderName, locationName, flags);

                            receivedItemsHelper.DequeueItem();
                        };
                    }
                    else { ClientMessageBox.Show("Connection to the AP-Server faild! Please check if you play the currect game!", "Failed Connecten"); }

                }

            }


            //MessageBox.Show("Erfolgreich mit dem AP-Server verbunden!");
            Console.WriteLine("Erfolgreich mit dem AP-Server verbunden!");

        }

        private void MessageLog_OnMessageReceived(Archipelago.MultiClient.Net.MessageLog.Messages.LogMessage message)
        {
            //MessageBox.Show(message.ToString());
            //logBox.AppendText(message.ToString() + Environment.NewLine);
        }

        private void AppendReceivedItemBox(string text)
        {
            if (receivedItemBox.InvokeRequired)
            {
                receivedItemBox.Invoke(new Action<string>(AppendReceivedItemBox), new object[] { text });
                return;
            }

            receivedItemBox.AppendText(text + Environment.NewLine);
        }
        public class ReceivedItemData
        {
            public long ItemId { get; set; }
            public string PlayerName { get; set; }
            public string ItemName { get; set; }
            public string SenderName { get; set; }
            public string LocationName { get; set; }
            public ItemFlags ItemFlags { get; set; }
        }

        private readonly SemaphoreSlim _saveLock = new(1, 1);

        private void SaveItemToJson(long itemId, string playerName, string itemName, string senderName, string locationName, ItemFlags flags)
        {
            if (string.IsNullOrWhiteSpace(GlobalVariables.RoomSeed))
                return;

            string logFilePath = Path.Combine(
                AppContext.BaseDirectory,
                GlobalVariables.RoomSeed + "_apreceiveditems.c3apsave");

            var itemEntry = new ReceivedItemData
            {
                ItemId = itemId,
                ItemName = itemName,
                ItemFlags = flags,
                PlayerName = playerName,
                SenderName = senderName,
                LocationName = locationName
            };

            _saveLock.Wait();
            try
            {
                var existingItems = new List<ReceivedItemData>();

                if (File.Exists(logFilePath))
                {
                    var lines = ReadAllLinesShared(logFilePath);
                    foreach (var line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line))
                            continue;

                        try
                        {
                            var parsed = JsonSerializer.Deserialize<ReceivedItemData>(line);
                            if (parsed != null)
                                existingItems.Add(parsed);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("Fehler beim Parsen eines Log-Eintrags: " + ex.Message);
                        }
                    }
                }

                // Falls ein Item wirklich nur einmal pro ItemId gespeichert werden soll:
                bool alreadyExists = existingItems.Any(x => x.ItemId == itemId);
                if (alreadyExists)
                    return;

                string jsonString = JsonSerializer.Serialize(itemEntry) + Environment.NewLine;
                AppendAllTextShared(logFilePath, jsonString);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Fehler beim Speichern eines Log-Eintrags: " + ex.Message);
            }
            finally
            {
                _saveLock.Release();
            }
        }

        private static string[] ReadAllLinesShared(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            var list = new List<string>();
            while (!sr.EndOfStream)
            {
                list.Add(sr.ReadLine() ?? string.Empty);
            }
            return list.ToArray();
        }

        private static void AppendAllTextShared(string path, string content)
        {
            using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
            using var sw = new StreamWriter(fs);
            sw.Write(content);
        }

        private void LoadItemsFromJson()
        {
            if (string.IsNullOrWhiteSpace(GlobalVariables.RoomSeed))
                return;

            string logFilePath = Path.Combine(
                AppContext.BaseDirectory,
                GlobalVariables.RoomSeed + "_apreceiveditems.c3apsave");

            if (!File.Exists(logFilePath))
                return;

            _saveLock.Wait();
            try
            {
                foreach (var line in ReadAllLinesShared(logFilePath))
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    try
                    {
                        var item = JsonSerializer.Deserialize<ReceivedItemData>(line);
                        if (item == null)
                            continue;

                        if (receivedItemBox.InvokeRequired)
                        {
                            receivedItemBox.Invoke(() =>
                                receivedItemBox.AppendText(item.ItemName + Environment.NewLine));
                        }
                        else
                        {
                            receivedItemBox.AppendText(item.ItemName + Environment.NewLine);
                        }

                        if (isHook())
                        {
                            OnItemReceived(item.ItemId);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("Fehler beim Laden eines Log-Eintrags: " + ex.Message);
                    }
                }
            }
            finally
            {
                _saveLock.Release();
            }
        }

        private void richTextBox1_GotFocus(object sender, EventArgs e)
        {

            this.ActiveControl = crystal;
        }

        private void sendToPopup(long APItemId, string itemName, string itemLocation)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() =>
                {
                    itemPopup.EnqueueItem(APItemId, itemName, itemLocation);
                }));
            }
            else
            {
                itemPopup.EnqueueItem(APItemId, itemName, itemLocation);
            }
        }

        private void timer2_Tick(object sender, EventArgs e)
        {

            //updateChanges();

            //checkDeath(isInLevel(), C3AP_Client.LevelData.isInBonus(), crashAniID, slotName.Text);


            if (APManager.IsConnected)
            {
                
            }

        }

        private void alreadyReceivedItems()
        {
            if (APManager.IsConnected)
            {
                var receivedItems = APManager.Session.Items.AllItemsReceived;

                foreach (var item in receivedItems)
                {
                    //setNonPlayedItems(item.ItemId);
                }
                //ClientMessageBox.Show("All Items transferd!", "Archipelago Status");
                //MessageBox.Show("Alle empfangenen Items wurden mit dem Spielstand abgeglichen!", "Abgleich beendet");
            }
        }


        private void btnMenu(object sender, EventArgs e)
        {
            menuAni.Start();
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

        private void btnLog_Click(object sender, EventArgs e)
        {
            switchBTN(0);
        }
        private void btnLogHover_Click(object sender, EventArgs e)
        {
            if (btn_labellog.ForeColor != System.Drawing.Color.White)
            {
                btn_labellog.ForeColor = System.Drawing.Color.Silver;
            }
        }

        private void btnLog_Leave(object sender, EventArgs e)
        {
            if (btn_selectlog.Visible) { btn_labellog.ForeColor = System.Drawing.Color.White; }
            else { btn_labellog.ForeColor = System.Drawing.Color.Gray; }
        }

        private void btnHints_Click(object sender, EventArgs e)
        {
            switchBTN(1);
        }
        private void btnHintsHover_Click(object sender, EventArgs e)
        {
            if (btn_labelhints.ForeColor != System.Drawing.Color.White)
            {
                btn_labelhints.ForeColor = System.Drawing.Color.Silver;
            }
        }

        private void btnHints_Leave(object sender, EventArgs e)
        {
            if (btn_selecthints.Visible) { btn_labelhints.ForeColor = System.Drawing.Color.White; }
            else { btn_labelhints.ForeColor = System.Drawing.Color.Gray; }
        }

        private void btnReceivedItems_Click(object sender, EventArgs e)
        {
            switchBTN(2);
        }
        private void btnReceivedItemsHover_Click(object sender, EventArgs e)
        {
            if (btn_labelreceivedItems.ForeColor != System.Drawing.Color.White)
            {
                btn_labelreceivedItems.ForeColor = System.Drawing.Color.Silver;
            }
        }
        private void btnReceivedItems_Leave(object sender, EventArgs e)
        {
            if (btn_selectrecItems.Visible) { btn_labelreceivedItems.ForeColor = System.Drawing.Color.White; }
            else { btn_labelreceivedItems.ForeColor = System.Drawing.Color.Gray; }
        }

        private void btnGame_Click(object sender, EventArgs e)
        {
            switchBTN(3);
        }

        private void btnGameStats_Hover(object sender, EventArgs e)
        {
            if (btn_labelgame.ForeColor != System.Drawing.Color.White)
            {
                btn_labelgame.ForeColor = System.Drawing.Color.Silver;
            }
        }
        private void btnGameStats_Leave(object sender, EventArgs e)
        {
            if (btn_selectgame.Visible) { btn_labelgame.ForeColor = System.Drawing.Color.White; }
            else { btn_labelgame.ForeColor = System.Drawing.Color.Gray; }
        }

        private void AppendColoredLog(string playerName, string itemName, ItemFlags itemFlags, string senderName, string locationName)
        {
            if (logBox.InvokeRequired)
            {
                logBox.Invoke(new Action<string, string, ItemFlags, string, string>(AppendColoredLog), new object[] { playerName, itemName, itemFlags, senderName, locationName });
                return;
            }

            if (playerName == senderName)
            {
                logBox.SelectionColor = System.Drawing.Color.Beige;
                logBox.AppendText(playerName);

                logBox.SelectionColor = logBox.ForeColor;
                logBox.AppendText(" found their ");
            }
            else
            {
                logBox.SelectionColor = System.Drawing.Color.Orange;
                logBox.AppendText(senderName);

                logBox.SelectionColor = logBox.ForeColor;
                logBox.AppendText(" sent ");
            }

            if (itemFlags.HasFlag(ItemFlags.Advancement))
            {
                logBox.SelectionColor = System.Drawing.Color.FromArgb(175, 153, 239);
            }
            else if (itemFlags.HasFlag(ItemFlags.None))
            {
                logBox.SelectionColor = System.Drawing.Color.FromArgb(0, 238, 238);
            }
            else if (itemFlags.HasFlag(ItemFlags.Trap))
            {
                logBox.SelectionColor = System.Drawing.Color.FromArgb(131, 63, 51);
            }
            else // Filler / Junk
            {
                logBox.SelectionColor = System.Drawing.Color.FromArgb(50, 131, 125);
            }

            logBox.AppendText(itemName);

            logBox.SelectionColor = logBox.ForeColor;
            if (playerName != senderName) { logBox.AppendText(" to "); }
            else { logBox.AppendText(" "); }

            if (playerName != senderName) { logBox.SelectionColor = System.Drawing.Color.Orange; logBox.AppendText(senderName); }
            else { logBox.SelectionColor = System.Drawing.Color.Beige; logBox.AppendText(playerName); }

            logBox.SelectionColor = logBox.ForeColor;
            logBox.AppendText(" (");

            logBox.SelectionColor = System.Drawing.Color.FromArgb(0, 255, 127);
            logBox.AppendText(locationName);

            logBox.SelectionColor = logBox.ForeColor;
            logBox.AppendText(")" + Environment.NewLine);
            logBox.SelectionStart = logBox.Text.Length;
            logBox.ScrollToCaret();
        }

        private void switchBTN(int btn)
        {
            switch (btn)
            {
                case 0:
                    btn_labellog.ForeColor = System.Drawing.Color.White;
                    btn_selectlog.Visible = true;

                    btn_labelhints.ForeColor = System.Drawing.Color.Gray;
                    btn_selecthints.Visible = false;

                    btn_labelreceivedItems.ForeColor = System.Drawing.Color.Gray;
                    btn_selectrecItems.Visible = false;

                    btn_labelgame.ForeColor = System.Drawing.Color.Gray;
                    btn_selectgame.Visible = false;

                    panel_Log.Visible = true;
                    panel_Hints.Visible = false;
                    panel_ReceivedItems.Visible = false;
                    panel_gamestats.Visible = false;
                    break;

                case 1:
                    btn_labellog.ForeColor = System.Drawing.Color.Gray;
                    btn_selectlog.Visible = false;

                    btn_labelhints.ForeColor = System.Drawing.Color.White;
                    btn_selecthints.Visible = true;

                    btn_labelreceivedItems.ForeColor = System.Drawing.Color.Gray;
                    btn_selectrecItems.Visible = false;

                    btn_labelgame.ForeColor = System.Drawing.Color.Gray;
                    btn_selectgame.Visible = false;

                    panel_Log.Visible = false;
                    panel_Hints.Visible = true;
                    panel_ReceivedItems.Visible = false;
                    panel_gamestats.Visible = false;
                    break;

                case 2:
                    btn_labellog.ForeColor = System.Drawing.Color.Gray;
                    btn_selectlog.Visible = false;

                    btn_labelhints.ForeColor = System.Drawing.Color.Gray;
                    btn_selecthints.Visible = false;

                    btn_labelreceivedItems.ForeColor = System.Drawing.Color.White;
                    btn_selectrecItems.Visible = true;

                    btn_labelgame.ForeColor = System.Drawing.Color.Gray;
                    btn_selectgame.Visible = false;

                    panel_Log.Visible = false;
                    panel_Hints.Visible = false;
                    panel_ReceivedItems.Visible = true;
                    panel_gamestats.Visible = false;
                    break;

                case 3:
                    btn_labellog.ForeColor = System.Drawing.Color.Gray;
                    btn_selectlog.Visible = false;

                    btn_labelhints.ForeColor = System.Drawing.Color.Gray;
                    btn_selecthints.Visible = false;

                    btn_labelreceivedItems.ForeColor = System.Drawing.Color.Gray;
                    btn_selectrecItems.Visible = false;

                    btn_labelgame.ForeColor = System.Drawing.Color.White;
                    btn_selectgame.Visible = true;

                    panel_Log.Visible = false;
                    panel_Hints.Visible = false;
                    panel_ReceivedItems.Visible = false;
                    panel_gamestats.Visible = true;
                    break;
            }
        }

        private void closeApplication(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void minApplication(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Normal)
            {
                WindowState = FormWindowState.Minimized;
            }
        }

        private void button6_Click(object sender, EventArgs e)
        {
            Properties.Settings.Default.hostName = hostName.Text;
            Properties.Settings.Default.slotName = slotName.Text;
            Properties.Settings.Default.hostPass = password.Text;
            Properties.Settings.Default.autoStart = duckAutoStart.Checked;

            if (duckAutoStart.Checked == true)
            {
                if (Properties.Settings.Default.duckPath == "")
                {
                    //searchDucktationFile();
                }
            }

            Properties.Settings.Default.Save();
        }

        private bool is100PercentCompleted()
        {
            // Beispiel: Du zählst die gesammelten Items aus deinen Speicher-Methoden oder Variablen
            int totalCrystals = GetCollectedCrystalsCount(); // Sollte 25 sein
            int totalGems = GetCollectedGemsCount();         // Mindestens 42 für 100%
            int totalRelics = GetCollectedRelicsCount();     // Mindestens 28 für 100%

            // Die Bedingung für das wahre Ende / 100% laut Text:
            if (totalCrystals >= 25 && totalGems >= 42 && totalRelics >= 28)
            {
                return true;
            }

            return false;
        }

        private int GetCollectedCrystalsCount()
        {
            int count = 0;

            if (!APManager.IsConnected || APManager.Session?.Items?.AllItemsReceived == null)
                return 0;

            var receivedItemIds = APManager.Session.Items.AllItemsReceived
                .Select(item => item.ItemId)
                .ToHashSet();

            for (int levelNum = 1; levelNum <= 25; levelNum++)
            {
                LevelInfo? level = LevelInfoData.FirstOrDefault(l => l.LevelNumber == levelNum);
                if (level?.Crystal == null)
                    continue;

                // Falls isLevelCyrstalSaved die LevelID erwartet, hier level.LevelID übergeben
                bool savedInGame = isLevelCyrstalSaved(level.LevelNumber);
                bool receivedFromAp = level.Crystal.LevelAPItemId != 0 &&
                                      receivedItemIds.Contains(level.Crystal.LevelAPItemId);

                if (savedInGame || receivedFromAp)
                {
                    count++;
                }
            }

            return count;
        }

        private int GetCollectedGemsCount()
        {
            int count = 0;

            bool hasApSession = APManager.IsConnected && APManager.Session?.Items?.AllItemsReceived != null;
            if (!hasApSession)
            {
                //MessageBox.Show($"[Gems] AP nicht bereit (IsConnected={APManager.IsConnected}, SessionNull={APManager.Session == null}, ItemsNull={APManager.Session?.Items == null})");
            }

            HashSet<long> receivedItemIds = hasApSession
                ? APManager.Session!.Items.AllItemsReceived.Select(item => item.ItemId).ToHashSet()
                : new HashSet<long>();

            for (int levelNum = 1; levelNum <= 30; levelNum++)
            {
                LevelInfo? level = LevelInfoData.FirstOrDefault(l => l.LevelNumber == levelNum);
                if (level == null)
                    continue;

                bool savedBoxGemInGame = isLevelClearGemBoxSaved(level.LevelNumber);
                bool receivedBoxGemFromAp = level.ClearGemBox != null &&
                                            level.ClearGemBox.LevelAPItemId != 0 &&
                                            receivedItemIds.Contains(level.ClearGemBox.LevelAPItemId);

                bool savedGemInGame = isLevelClearGemSaved(level.LevelNumber);
                bool receivedGemFromAp = level.ClearGem != null &&
                                         level.ClearGem.LevelAPItemId != 0 &&
                                         receivedItemIds.Contains(level.ClearGem.LevelAPItemId);

                bool savedColorGemInGame = isLevelColoredGemSaved(level.LevelNumber);
                bool receivedColorGemFromAp = level.ColorGem != null &&
                                              level.ColorGem.LevelAPItemId != 0 &&
                                              receivedItemIds.Contains(level.ColorGem.LevelAPItemId);

                if (savedBoxGemInGame || receivedBoxGemFromAp) count++;
                if (savedGemInGame || receivedGemFromAp) count++;
                if (savedColorGemInGame || receivedColorGemFromAp) count++;
            }

            return count;
        }

        private int GetCollectedRelicsCount()
        {
            int count = 0;

            if (!APManager.IsConnected || APManager.Session?.Items?.AllItemsReceived == null)
                return 0;

            var receivedItemIds = APManager.Session.Items.AllItemsReceived
                .Select(item => item.ItemId)
                .ToHashSet();

            for (int levelNum = 1; levelNum <= 30; levelNum++)
            {
                LevelInfo? level = LevelInfoData.FirstOrDefault(l => l.LevelNumber == levelNum);
                if (level?.SRelic == null)
                    continue;

                // Falls isLevelCyrstalSaved die LevelID erwartet, hier level.LevelID übergeben
                bool savedInGame = isLevelSRelicSaved(level.LevelNumber);
                bool receivedFromAp = false;
                /*if (GlobalVariables.timetrial == 0) 
                {
                    receivedFromAp = level.SRelic.LevelAPItemId != 0 &&
                                                  receivedItemIds.Contains(level.SRelic.LevelAPItemId);
                }
                else if (GlobalVariables.timetrial == 1) 
                {
                    receivedFromAp = level.GRelic.LevelAPItemId != 0 &&
                                                  receivedItemIds.Contains(level.GRelic.LevelAPItemId);
                }
                else if (GlobalVariables.timetrial == 2) 
                {
                    receivedFromAp = level.PRelic.LevelAPItemId != 0 &&
                                                  receivedItemIds.Contains(level.PRelic.LevelAPItemId);
                }*/

                receivedFromAp = level.SRelic.LevelAPItemId != 0 &&
                                                  receivedItemIds.Contains(level.SRelic.LevelAPItemId);

                if (savedInGame || receivedFromAp)
                {
                    count++;
                }
            }

            return count;
        }

        private bool is105PercentCompleted()
        {
            /*byte[] saveBytes = getColoredGemReserve((int)ColoredGemSavedAddress);


            if (saveBytes != null && saveBytes.Length > 0)
            {
                int byteIndex = 0;
                int bitPosition = 7;

                return (saveBytes[byteIndex] & (1 << bitPosition)) != 0;
            }*/

            return false;
        }

        private bool goalAlreadySent = false;

        private void CheckGameMemoryForGoal(long currentGoalSetting)
        {
            if (!APManager.IsConnected || goalAlreadySent) return;

            // Lese deine aktuellen Speicherwerte aus dem Spiel aus
            int currentLevelID = CurrentLevel.latelevelID; // Beispiel-Funktion für deine Level-Adresse
            int currentGameState = CurrentLevel.gameState;// Beispiel-Funktion für den GameState

            // Optional: Hier kannst du auch deine Prozent-Zahl aus dem Speicher lesen (z.B. für 100% / 105%)
            // float gamePercentage = GetGamePercentage(); 

            bool reachedGoal = false;

            // 1. Normales Goal: LevelID 7 und GameState 3 (z.B. Cortex besiegt)
            if (currentGoalSetting == 0)
            {
                if (currentLevelID == 7 && currentGameState == 3 && GetCollectedCrystalsCount() == 25 || currentLevelID == 0x29 && GetCollectedCrystalsCount() == 25)
                {
                    reachedGoal = true;
                }
            }

            else if (currentGoalSetting == 1)
            {
                if (is100PercentCompleted() && currentLevelID == 7 && currentGameState == 3 || currentLevelID == 0x2a)
                {
                    reachedGoal = true;
                }
            }
            // 3. 105% Goal: (Beispiel: Alles komplett)
            else if (currentGoalSetting == 2)
            {
                if (is105PercentCompleted())
                {
                    reachedGoal = true;
                }
            }

            // Wenn das Ziel durch die Speicherwerte erfüllt wurde -> An Archipelago senden!
            if (reachedGoal)
            {

                APManager.Session.SetGoalAchieved();
                //APManager.Session.Socket.Send(Newtonsoft.Json.JsonConvert.SerializeObject(statusPacket));
                goalAlreadySent = true;

                ClientMessageBox.Show("Congraulation for finishing the Game!", "Win!");
            }
        }

        private void timer4_Tick(object sender, EventArgs e)
        {
            if (isProcessRunning().Length != 0)
            {
                isProcess = true;
                targetProcess = GetProcess();

                if (File.Exists(Properties.Settings.Default.gamePath))
                {
                    /*if (checkGameFileRegion(Properties.Settings.Default.gamePath, out string game))
                    {
                        if (game.Contains("US"))
                        {
                            //GameConfig.LoadUSAddresses();
                            regionFlag.Image = C3AP_Client.Properties.Resources.USCA;
                            //timer1.Enabled = true;
                            //waitTimer.Start();
                        }
                        else
                        {
                            //GameConfig.LoadEUAddresses();
                            regionFlag.Image = C3AP_Client.Properties.Resources.EU;
                            //timer1.Enabled = true;
                            //waitTimer.Start();
                        }
                    }*/
                }
                else
                {
                    
                }

                timer4.Stop();
            }

            //regionLabel.Text = "Game Region: " + GetRegion(ramBase, targetProcess);

        }

        private void openDuckFileDialog(object sender, EventArgs e)
        {
            //if (searchDucktationFile() == true) { duckFilePath.Text = Properties.Settings.Default.duckPath; }
        }

        private void openGameFileDialog(object sender, EventArgs e)
        {
            //if (searchGameFile() == true) { gameFilePath.Text = Properties.Settings.Default.gamePath; }
        }

        private void openTracker(object sender, EventArgs e)
        {

            if (isTracker == false)
            {
                tracker.Show();
                isTracker = true;
            }
            else
            {
                tracker.Hide();
                isTracker = false;
            }

        }

        private void updateCountp2(object sender, EventArgs e)
        {
            int liveP1 = liveCountp1.Width;
            int liveP1Pos = liveCountp1.Location.X;
            liveCountp2.Location = new Point(liveP1Pos + liveP1, liveCountp2.Location.Y);
        }
        private void updateWumpaCountp2(object sender, EventArgs e)
        {
            int wumpaP1 = wumpaCountp1.Width;
            int wumpaP1Pos = wumpaCountp1.Location.X;
            wumpaCountp2.Location = new Point(wumpaP1Pos + wumpaP1, wumpaCountp2.Location.Y);
        }

        private void updateBoxCountp2(object sender, EventArgs e)
        {
            int boxP1 = boxCountp1.Width;
            int boxP1Pos = boxCountp1.Location.X;

            int sboxP1 = sboxp1.Width;
            int sboxP1Pos = sboxp1.Location.X;

            boxCountp2.Location = new Point(boxP1Pos + boxP1, boxCountp2.Location.Y);
            sboxp2.Location = new Point(sboxP1Pos + sboxP1, sboxp2.Location.Y);

            if (boxCountp2.Image == null)
            {
                maxboxCount.Location = new Point(boxP1Pos + boxP1, maxboxCount.Location.Y);
            }
        }
        private void updateBoxCountp3(object sender, EventArgs e)
        {
            int boxP2 = boxCountp2.Width;
            int boxP2Pos = boxCountp2.Location.X;

            int sboxP2 = sboxp2.Width;
            int sboxP2Pos = sboxp2.Location.X;

            boxCountp3.Location = new Point(boxP2Pos + boxP2, boxCountp3.Location.Y);
            sboxp3.Location = new Point(sboxP2Pos + sboxP2, sboxp3.Location.Y);

            if (boxCountp3.Image == null)
            {
                maxboxCount.Location = new Point(boxP2Pos + boxP2, maxboxCount.Location.Y);
            }
        }

        private void updateMaxbox(object sender, EventArgs e)
        {
            int boxP3 = boxCountp3.Width;
            int boxP3Pos = boxCountp3.Location.X;

            int sboxP3 = sboxp3.Width;
            int sboxP3Pos = sboxp3.Location.X;

            maxboxCount.Location = new Point(boxP3Pos + boxP3, maxboxCount.Location.Y);
        }

        private void updateLiveCounter(int lives, int levelId)
        {
            int liveP1 = liveCountp1.Width;
            int liveP1Pos = liveCountp1.Location.X;
            liveCountp2.Location = new Point(liveP1Pos + liveP1, liveCountp2.Location.Y);

            LevelInfo level = LevelInfoData.FirstOrDefault(l => l.LevelID == CurrentLevel.levelID);
            if (level.IsLevel == true)
            {
                if (lives < 10)
                {
                    liveCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("live" + lives);
                    liveCountp2.Image = null;
                }
                else
                {
                    int CountP1 = lives / 10;
                    int CountP2 = lives % 10;

                    liveCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("live" + CountP1);
                    liveCountp2.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("live" + CountP2);
                }
            }
            else { liveCountp1.Image = Properties.Resources.livenone; liveCountp2.Image = Properties.Resources.livenone; }
            
        }

        private void updateWumpaCounter(int wumpa, int levelId)
        {
            int wumpaP1 = wumpaCountp1.Width;
            int wumpaP1Pos = wumpaCountp1.Location.X;
            wumpaCountp2.Location = new Point(wumpaP1Pos + wumpaP1, wumpaCountp2.Location.Y);

            LevelInfo level = LevelInfoData.FirstOrDefault(l => l.LevelID == CurrentLevel.levelID);
            if (level.IsLevel == true)
            {
                if (wumpa < 10)
                {
                    wumpaCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("wumpa" + wumpa);
                    wumpaCountp2.Image = null;
                }
                else
                {
                    int CountP1 = wumpa / 10;
                    int CountP2 = wumpa % 10;

                    wumpaCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("wumpa" + CountP1);
                    wumpaCountp2.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("wumpa" + CountP2);
                }
            }
            else { wumpaCountp1.Image = Properties.Resources.wumpanone; wumpaCountp2.Image = Properties.Resources.wumpanone; }
            
        }

        private void updateBoxCounter(int box)
        {

            if (box < 10)
            {
                boxCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("box" + box);
                boxCountp2.Image = null;
                boxCountp3.Image = null;
            }
            else if (box >= 10 && box < 100)
            {
                int CountP1 = box / 10;
                int CountP2 = box % 10;
                boxCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("box" + CountP1);
                boxCountp2.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("box" + CountP2);
                boxCountp3.Image = null;
            }
            else
            {
                int CountP1 = box / 100;
                int CountP2 = (box / 10) % 10;
                int CountP3 = box % 10;

                boxCountp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("box" + CountP1);
                boxCountp2.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("box" + CountP2);
                boxCountp3.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("box" + CountP3);
            }
        }

        private void updateMaxBoxCounter(int box)
        {


            if (box < 10)
            {
                sboxp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("sbox" + box);
                sboxp2.Image = null;
                sboxp3.Image = null;
            }
            else if (box >= 10 && box < 100)
            {
                int CountP1 = box / 10;
                int CountP2 = box % 10;
                sboxp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("sbox" + CountP1);
                sboxp2.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("sbox" + CountP2);
                sboxp3.Image = null;
            }
            else
            {
                int CountP1 = box / 100;
                int CountP2 = (box / 10) % 10;
                int CountP3 = box % 10;

                sboxp1.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("sbox" + CountP1);
                sboxp2.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("sbox" + CountP2);
                sboxp3.Image = (System.Drawing.Image)Properties.Resources.ResourceManager.GetObject("sbox" + CountP3);
            }
        }

        private void receivePopUp(string itemName, long itemId)
        {
            if (itemName.Contains("Crystal"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.Crystal != null && l.Crystal.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Crystal", level.LevelName);
                }
            }
            else if (itemName.Contains("Clear Gem (Box)"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ClearGemBox != null && l.ClearGemBox.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Clear Gem (Box)", level.LevelName);
                }
            }
            else if (itemName.Contains("Clear Gem"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ClearGem != null && l.ClearGem.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Clear Gem", level.LevelName);
                }
            }
            else if (itemName.Contains("Blue Gem"))
            {
               LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ColorGem != null && l.ColorGem.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Blue Gem", level.LevelName);
                }
            }
            else if (itemName.Contains("Red Gem"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ColorGem != null && l.ColorGem.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Red Gem", level.LevelName);
                }
            }
            else if (itemName.Contains("Purple Gem"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ColorGem != null && l.ColorGem.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Purple Gem", level.LevelName);
                }
            }
            else if (itemName.Contains("Green Gem"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ColorGem != null && l.ColorGem.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Green Gem", level.LevelName);
                }
            }
            else if (itemName.Contains("Yellow Gem"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.ColorGem != null && l.ColorGem.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Yellow Gem", level.LevelName);
                }
            }
            else if (itemName.Contains("Relic"))
            {
                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.SRelic != null && l.SRelic.LevelAPItemId == itemId);

                if (level != null)
                {
                    sendToPopup(itemId, "Relic", level.LevelName);
                }
            }

            else if (itemName.Contains("Body Slam"))
            {
                sendToPopup(142168, "Body Slam", "PowerUp");
            }
            else if (itemName.Contains("Double Jump"))
            {
                sendToPopup(142169, "Double Jump", "PowerUp");
            }
            else if (itemName.Contains("Tornado Spin"))
            {
                sendToPopup(142170, "Tornado Spin", "PowerUp");
            }
            else if (itemName.Contains("Bazooka"))
            {
                sendToPopup(142171, "Fruit Bazooka", "PowerUp");
            }
            else if (itemName.Contains("Crash Dash"))
            {
                sendToPopup(142172, "Crash Dash", "PowerUp");
            }

            //Gimmicks
            else if (itemName.Contains("Tiger"))
            {
                sendToPopup(142173, "Tiger", "Gimmick");
            }
            else if (itemName.Contains("Baby-T"))
            {
                sendToPopup(142174, "Baby-T", "Gimmick");
            }
            else if (itemName.Contains("Jet Sub"))
            {
                sendToPopup(142175, "Jet Sub", "Gimmick");
            }
            else if (itemName.Contains("Jet Ski"))
            {
                sendToPopup(142176, "Jet Ski", "Gimmick");
            }
            else if (itemName.Contains("Motorbike"))
            {
                sendToPopup(142177, "Motorbike", "Gimmick");
            }
            else if (itemName.Contains("Airplane"))
            {
                sendToPopup(142178, "Airplane", "Gimmick");
            }
            else if (itemName.Contains("Firefly"))
            {
                sendToPopup(142180, "Firefly", "Gimmick");
            }
        }

        private void HandleDeathLink(DeathLink deathLink)
        {
            //CrashDeathLink.onKillCrash(gameLateLevelID);
        }

        private void gameCheck_Tick(object sender, EventArgs e)
        {
            if (ramAddress == IntPtr.Zero || ramBase == IntPtr.Zero)
            {
                IntPtr process = GetProcess();
                if (process == IntPtr.Zero)
                    return;

                ramBase = FindRamBySignature(process);
                if (ramBase == IntPtr.Zero)
                    return;

                GetRegion(ramBase, process);
            }
            if(GlobalVariables.processRun == true) { duck_status.Image = Properties.Resources.duckstation_on; }
            else { duck_status.Image = Properties.Resources.duckstation_off; }
            if (GlobalVariables.region == 1) { regionFlag.Image = C3AP_Client.Properties.Resources.USCA; }
            else { regionFlag.Image = C3AP_Client.Properties.Resources.EU; }

            if (ramAddress != null) 
            {
                int levelId = getLevelID();
                int lateLevelId = getLateLevelID();
                int gameState = getGameState();

                CurrentLevel.levelID = levelId;
                CurrentLevel.latelevelID = lateLevelId;
                CurrentLevel.gameState = gameState;

                LevelInfo level = LevelInfoData.FirstOrDefault(l => l.LevelID == CurrentLevel.levelID);

                updateChanges();

                levelName.Text = level.LevelName;
                levelID.Text = "LevelID: " + levelId + " is in State: " + gameState;
                latelevelId.Text = "LevelID: " + lateLevelId + " is in State: " + gameState;
                aniID.Text = "EventID: " + getEventID();
                lives.Text = "Lives: " + getLives();
                updateLiveCounter(getLives(), levelId);
                wumpa.Text = "Wumpa Fruits: " + getWumpa();
                updateWumpaCounter(getWumpa(), levelId);
                crates.Text = "Crates: " + getCrates() + " / " + getLevelCrates(levelId);
                updateBoxCounter(getCrates());
                updateMaxBoxCounter(getLevelCrates(levelId));
                crystal.Text = "Crystal is reserved [ " + GameCheck.isCyrstalReserved().ToString() + " ]";
                crystalReserve.Text = "Crystal is saved [ " + GameCheck.isCyrstalSaved().ToString() +" ]";
                label7.Text = "Crystal Count: " + GetCollectedCrystalsCount().ToString();
                label8.Text = "Gem Count: " + GetCollectedGemsCount().ToString();
                //label6.Text = GlobalVariables.exitLocations.ToString();
                //label5.Text = "SRelic is: " + isSRelicReserved(CurrentLevel.levelID).ToString();
                srelicCount.Text = "Relic Count: " + GetCollectedRelicsCount().ToString();
                if (isHook()) { hookLabel.Text = "Hook is: [ Actived ]"; }
                else { hookLabel.Text = "Hook is: [ Deactived ]"; }

                if (APManager.IsConnected) { apConnection.Image = Properties.Resources.ap_on; CheckGameMemoryForGoal(GlobalVariables.goal); }
                else { apConnection.Image = Properties.Resources.ap_off; }
            }
        }
        public static void startDucktation(string duckExe, string romFile)
        {
            try
            {
                if (!File.Exists(duckExe))
                {
                    ClientMessageBox.Show("DuckStation was not found at the specified path.", "Error");
                    return;
                }

                if (!File.Exists(romFile))
                {
                    ClientMessageBox.Show("The Game file wasn't found!", "Error");
                    return;
                }

                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = duckExe,
                    Arguments = $"\"{romFile}\" -resume",
                    UseShellExecute = true
                };

                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                ClientMessageBox.Show($"Error at starting from DuckStation: {ex.Message}", "Error");
            }
        }
    }
}

    import javax.swing.*;
import java.awt.*;
import java.awt.event.*;
import java.io.*;
import java.nio.file.*;

public class LevelEditor extends JFrame {
    private static final int COLS = 20, ROWS = 12, TILE_SIZE = 40;
    private int[][] grid = new int[ROWS][COLS];
    private int[][] rotGrid = new int[ROWS][COLS];

    private int selectedTile = 1;
    private int currentRotation = 0;
    private boolean showHitboxes = false;
    private GridPanel gridPanel;
    private JLabel statusLabel;

    public LevelEditor() {
        setTitle("Gelly - Editor de Niveles");
        setDefaultCloseOperation(JFrame.EXIT_ON_CLOSE);
        setLayout(new BorderLayout());

        JPanel toolbar = new JPanel(new FlowLayout(FlowLayout.LEFT, 4, 4));
        String[] tools = {"Borrador", "Bloque", "Trampolín", "Ventilador", "Inicio", "Meta", "Invisible", "Gelatina"};
        int[] ids = {0, 1, 2, 3, 4, 5, 6, 7};

        for (int i = 0; i < tools.length; i++) {
            int id = ids[i];
            JButton btn = new JButton(tools[i]);
            btn.addActionListener(e -> selectTool(id));
            toolbar.add(btn);
        }

        JButton btnRotate = new JButton("Girar");
        btnRotate.addActionListener(e -> rotateBrush());
        toolbar.add(btnRotate);

        JToggleButton btnHitbox = new JToggleButton("Hitboxes");
        btnHitbox.addActionListener(e -> { showHitboxes = btnHitbox.isSelected(); gridPanel.repaint(); });
        toolbar.add(btnHitbox);

        JButton btnSave = new JButton("Guardar");
        btnSave.addActionListener(e -> saveJson(null));
        toolbar.add(btnSave);

        JButton btnLoad = new JButton("Cargar");
        btnLoad.addActionListener(e -> loadJson());
        toolbar.add(btnLoad);

        JButton btnPlay = new JButton("Probar Nivel");
        btnPlay.setBackground(new Color(40, 160, 80));
        btnPlay.setForeground(Color.WHITE);
        btnPlay.addActionListener(e -> playTestLevel());
        toolbar.add(btnPlay);

        add(toolbar, BorderLayout.NORTH);
        gridPanel = new GridPanel();
        add(gridPanel, BorderLayout.CENTER);

        statusLabel = new JLabel("Herramienta: Bloque | Dirección: Arriba | Clic Izq: Poner | Der: Borrar");
        statusLabel.setBorder(BorderFactory.createEmptyBorder(4, 8, 4, 8));
        add(statusLabel, BorderLayout.SOUTH);

        setupKeyBindings();
        pack();
        setLocationRelativeTo(null);
        setResizable(false);
    }

    private void setupKeyBindings() {
        JRootPane root = getRootPane();
        root.getInputMap(JComponent.WHEN_IN_FOCUSED_WINDOW).put(KeyStroke.getKeyStroke("R"), "rotate");
        root.getActionMap().put("rotate", new AbstractAction() {
            public void actionPerformed(ActionEvent e) { rotateBrush(); }
        });
    }

    private void rotateBrush() {
        currentRotation = (currentRotation + 1) % 4;
        updateStatus();
    }

    private void selectTool(int id) {
        selectedTile = id;
        updateStatus();
    }

    private String getToolName(int id) {
        return switch (id) {
            case 0 -> "Borrador";
            case 1 -> "Bloque";
            case 2 -> "Trampolín";
            case 3 -> "Ventilador";
            case 4 -> "Inicio";
            case 5 -> "Meta";
            case 6 -> "Bloque Invisible";
            case 7 -> "Gelatina";
            default -> "Desconocido";
        };
    }

    private String getDirectionName(int rot) {
        return switch (rot) {
            case 0 -> "Arriba";
            case 1 -> "Derecha";
            case 2 -> "Abajo";
            case 3 -> "Izquierda";
            default -> "Arriba";
        };
    }

    private void updateStatus() {
        statusLabel.setText("Herramienta: " + getToolName(selectedTile) + " | Dirección: " + getDirectionName(currentRotation));
    }

    private void playTestLevel() {
        File assetsDir = new File("assets");
        if (!assetsDir.exists()) assetsDir.mkdirs();

        Path levelPath = Paths.get(assetsDir.getAbsolutePath(), "level1.json");
        Path backupPath = Paths.get(assetsDir.getAbsolutePath(), "level1.json.bak");
        boolean hadOriginalFile = Files.exists(levelPath);

        try {
            if (hadOriginalFile) Files.copy(levelPath, backupPath, StandardCopyOption.REPLACE_EXISTING);
            saveJson(levelPath.toString());
            statusLabel.setText("Probando nivel... Cierra el juego para restaurar el archivo original.");

            new Thread(() -> {
                try {
                    Process process = new ProcessBuilder("dotnet", "run").start();
                    process.waitFor();

                    if (hadOriginalFile && Files.exists(backupPath)) {
                        Files.move(backupPath, levelPath, StandardCopyOption.REPLACE_EXISTING);
                    } else {
                        Files.deleteIfExists(levelPath);
                    }
                    SwingUtilities.invokeLater(() -> statusLabel.setText("Prueba terminada. Archivo restaurado."));
                } catch (Exception ex) {
                    SwingUtilities.invokeLater(() -> statusLabel.setText("Error en prueba: " + ex.getMessage()));
                }
            }).start();
        } catch (IOException ex) {
            statusLabel.setText("Error al respaldar: " + ex.getMessage());
        }
    }

    private void saveJson(String fixedPath) {
        String path = fixedPath;
        if (path == null) {
            JFileChooser fc = new JFileChooser(new File("assets"));
            fc.setDialogTitle("Guardar Nivel JSON");
            if (fc.showSaveDialog(this) != JFileChooser.APPROVE_OPTION) return;
            path = fc.getSelectedFile().getAbsolutePath();
            if (!path.endsWith(".json")) path += ".json";
        }
        StringBuilder sb = new StringBuilder("{\n  \"tileSize\": 40,\n  \"grid\": [\n");
        for (int r = 0; r < ROWS; r++) {
            sb.append("    [");
            for (int c = 0; c < COLS; c++) sb.append(grid[r][c]).append(c < COLS - 1 ? "," : "");
            sb.append("]").append(r < ROWS - 1 ? ",\n" : "\n");
        }
        sb.append("  ],\n  \"rotations\": [\n");
        for (int r = 0; r < ROWS; r++) {
            sb.append("    [");
            for (int c = 0; c < COLS; c++) sb.append(rotGrid[r][c]).append(c < COLS - 1 ? "," : "");
            sb.append("]").append(r < ROWS - 1 ? ",\n" : "\n");
        }
        sb.append("  ]\n}");
        try (FileWriter fw = new FileWriter(path)) {
            fw.write(sb.toString());
            statusLabel.setText("Guardado en: " + path);
        } catch (IOException ex) {
            statusLabel.setText("Error al guardar.");
        }
    }

    private void loadJson() {
        JFileChooser fc = new JFileChooser(new File("assets"));
        fc.setDialogTitle("Cargar Nivel JSON");
        if (fc.showOpenDialog(this) != JFileChooser.APPROVE_OPTION) return;

        try {
            String content = Files.readString(fc.getSelectedFile().toPath());
            parseMatrix(content, "\"grid\":", grid);
            parseMatrix(content, "\"rotations\":", rotGrid);
            gridPanel.repaint();
            statusLabel.setText("Nivel cargado: " + fc.getSelectedFile().getName());
        } catch (Exception ex) {
            statusLabel.setText("Error al cargar el JSON.");
        }
    }

    private void parseMatrix(String json, String key, int[][] target) {
        int keyIndex = json.indexOf(key);
        if (keyIndex == -1) return;
        int start = json.indexOf("[[", keyIndex);
        int end = json.indexOf("]]", start);
        if (start == -1 || end == -1) return;

        String body = json.substring(start + 2, end);
        String[] rows = body.split("\\],\\s*\\[");
        for (int r = 0; r < Math.min(ROWS, rows.length); r++) {
            String[] nums = rows[r].split(",");
            for (int c = 0; c < Math.min(COLS, nums.length); c++) {
                target[r][c] = Integer.parseInt(nums[c].trim());
            }
        }
    }

    private class GridPanel extends JPanel {
        public GridPanel() {
            setPreferredSize(new Dimension(COLS * TILE_SIZE, ROWS * TILE_SIZE));
            setBackground(new Color(28, 28, 36));
            MouseAdapter ma = new MouseAdapter() {
                public void mousePressed(MouseEvent e) { paintTile(e); }
                public void mouseDragged(MouseEvent e) { paintTile(e); }
            };
            addMouseListener(ma);
            addMouseMotionListener(ma);
        }

        private void paintTile(MouseEvent e) {
            int c = e.getX() / TILE_SIZE, r = e.getY() / TILE_SIZE;
            if (r < 0 || r >= ROWS || c < 0 || c >= COLS) return;
            if (SwingUtilities.isRightMouseButton(e)) {
                grid[r][c] = 0; rotGrid[r][c] = 0;
            } else if (SwingUtilities.isLeftMouseButton(e)) {
                if (selectedTile == 4 || selectedTile == 5) {
                    for (int i = 0; i < ROWS; i++)
                        for (int j = 0; j < COLS; j++)
                            if (grid[i][j] == selectedTile) grid[i][j] = 0;
                }
                grid[r][c] = selectedTile;
                rotGrid[r][c] = currentRotation;
            }
            repaint();
        }

        protected void paintComponent(Graphics g) {
            super.paintComponent(g);
            Graphics2D g2 = (Graphics2D) g;
            for (int r = 0; r < ROWS; r++) {
                for (int c = 0; c < COLS; c++) {
                    int x = c * TILE_SIZE, y = r * TILE_SIZE;
                    drawTile(g2, x, y, grid[r][c], rotGrid[r][c]);
                    g2.setColor(new Color(255, 255, 255, 20));
                    g2.drawRect(x, y, TILE_SIZE, TILE_SIZE);
                }
            }
        }

        private void drawTile(Graphics2D g2, int x, int y, int id, int rot) {
            if (id == 1) {
                g2.setColor(new Color(70, 90, 100));
                g2.fillRect(x, y, TILE_SIZE, TILE_SIZE);
            } else if (id == 2) {
                g2.setColor(new Color(220, 20, 60));
                if (rot == 0) g2.fillRect(x, y + 25, 40, 15);
                else if (rot == 1) g2.fillRect(x, y, 15, 40);
                else if (rot == 2) g2.fillRect(x, y, 40, 15);
                else g2.fillRect(x + 25, y, 15, 40);
            } else if (id == 3) {
                g2.setColor(new Color(0, 255, 255, 40));
                if (rot == 0) g2.fillRect(x, y - 200, 40, 200);
                else if (rot == 1) g2.fillRect(x + 40, y, 200, 40);
                else if (rot == 2) g2.fillRect(x, y + 40, 40, 200);
                else g2.fillRect(x - 200, y, 200, 40);
                g2.setColor(Color.LIGHT_GRAY);
                if (rot == 0) g2.fillRect(x, y + 25, 40, 15);
                else if (rot == 1) g2.fillRect(x, y, 15, 40);
                else if (rot == 2) g2.fillRect(x, y, 40, 15);
                else g2.fillRect(x + 25, y, 15, 40);
            } else if (id == 4) {
                g2.setColor(Color.GREEN);
                g2.fillRect(x + 4, y + 4, 32, 32);
            } else if (id == 5) {
                g2.setColor(Color.ORANGE);
                g2.fillOval(x + 6, y + 6, 28, 28);
            } else if (id == 6) {
                g2.setColor(new Color(180, 100, 255, 70));
                g2.fillRect(x, y, 40, 40);
                g2.setColor(Color.MAGENTA);
                g2.drawRect(x + 2, y + 2, 36, 36);
            } else if (id == 7) {
                g2.setColor(new Color(255, 80, 180, 210));
                g2.fillRoundRect(x + 2, y + 6, 36, 34, 12, 12);
            }
            if (showHitboxes && id != 0) {
                g2.setColor(Color.RED);
                g2.drawRect(x, y, TILE_SIZE - 1, TILE_SIZE - 1);
            }
        }
    }

    public static void main(String[] args) {
        SwingUtilities.invokeLater(() -> new LevelEditor().setVisible(true));
    }
}

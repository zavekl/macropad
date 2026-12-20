#pragma once

#include <AnimatedGIF.h>
#include <Arduino_GFX_Library.h>
#include <SD.h>
#include <atomic>
#include <freertos/FreeRTOS.h>
#include <freertos/task.h>

// Un seul lecteur et un seul proprietaire du SPI pendant la lecture.
// Aucun framebuffer : uniquement le dictionnaire GIF et une ligne RGB565.
class MpadBootAnimation {
 public:
  MpadBootAnimation(Arduino_GFX& display, int lcdCs, int sdCs)
      : display(display), lcdCs(lcdCs), sdCs(sdCs) {}

  bool start(bool minimumBootDuration = true) {
    minimumDuration = minimumBootDuration ? durationMs : 0;
    timed = false;
    drawError = ioError = firstLine = false;
    previousX = previousY = previousW = previousH = 0;
    previousDisposal = 0;
    previousBackground = canvasBackground = 0;
    stripRows = 0;
    readRequests = sdRefills = 0;
    done.store(false, std::memory_order_relaxed);
    // Priorite au rendu pendant l'attente. La pile NimBLE reste active et la
    // tache rend regulierement la main ; aucune desactivation BLE n'est faite.
    if (xTaskCreate(task, "mpad-gif", 4096, this, 2, nullptr) == pdPASS) return true;
    Serial.println("GIF : creation de tache impossible, interface principale");
    done.store(true, std::memory_order_release);
    return false;
  }

  bool finished() const { return done.load(std::memory_order_acquire); }

  void requestMainWhenConnected(bool connected) {
    bleConnected.store(connected, std::memory_order_relaxed);
  }

 private:
  static constexpr uint32_t durationMs = 8000;
  static constexpr int width = 320, height = 480;
  Arduino_GFX& display;
  const int lcdCs, sdCs;
  AnimatedGIF gif;
  File file;
  uint8_t readCache[4096];
  int32_t cacheStart = -1, cacheCount = 0;
  uint32_t readRequests = 0, sdRefills = 0;
  uint16_t line[width];
  uint16_t sourceColumns[width];
  static constexpr int rowsPerStrip = 8;
  uint16_t strip[width * rowsPerStrip];
  int stripY = 0, stripRows = 0;
  std::atomic<bool> done{true};
  std::atomic<bool> bleConnected{false};
  uint32_t started = 0, firstStarted = 0;
  uint32_t minimumDuration = durationMs;
  bool timed = false, drawError = false, ioError = false, firstLine = false;
  int previousX = 0, previousY = 0, previousW = 0, previousH = 0;
  uint16_t previousBackground = 0;
  uint16_t canvasBackground = 0;
  int canvasWidth = width, canvasHeight = height;
  bool restoreInLine = false;

  int scaledX(int x) const { return (x * width + canvasWidth - 1) / canvasWidth; }
  int scaledY(int y) const { return (y * height + canvasHeight - 1) / canvasHeight; }
  uint8_t previousDisposal = 0;

  // AnimatedGIF n'a pas de contexte utilisateur pour son callback open.
  // Ce singleton n'est utilise que par l'unique tache de lecture du M'PAD.
  static MpadBootAnimation*& active() {
    static MpadBootAnimation* instance = nullptr;
    return instance;
  }

  bool shouldStop() const {
    return timed && uint32_t(millis() - firstStarted) >= minimumDuration &&
           bleConnected.load(std::memory_order_relaxed);
  }
  bool expired() const {
    return timed && (uint32_t(millis() - started) >= durationMs || shouldStop());
  }
  void selectSd() { digitalWrite(lcdCs, HIGH); }
  void selectDisplay() { digitalWrite(sdCs, HIGH); }

  void flushStrip() {
    if (!stripRows) return;
    if (!expired()) {
      selectDisplay();
      display.draw16bitRGBBitmap(0, stripY, strip, width, stripRows);
    }
    stripRows = 0;
  }

  void queueLine(int y) {
    if (stripRows && y != stripY + stripRows) flushStrip();
    if (!stripRows) stripY = y;
    memcpy(strip + stripRows * width, line, sizeof(line));
    if (++stripRows == rowsPerStrip) flushStrip();
  }

  static void* openFile(const char* path, int32_t* size) {
    auto& self = *active();
    self.selectSd();
    self.file = SD.open(path, FILE_READ);
    if (!self.file || self.file.isDirectory()) {
      self.file.close();
      return nullptr;
    }
    *size = self.file.size();
    self.cacheStart = -1;
    self.cacheCount = 0;
    // Couleur de fond dans la palette GLOBALE, meme si les images suivantes
    // possedent leur propre palette locale (disposal 2).
    uint8_t header[13], rgb[3];
    if (self.file.read(header, sizeof(header)) == sizeof(header) &&
        (header[10] & 0x80) &&
        header[11] < (2u << (header[10] & 7)) &&
        self.file.seek(13u + uint32_t(header[11]) * 3u) &&
        self.file.read(rgb, sizeof(rgb)) == sizeof(rgb)) {
      self.canvasBackground = ((rgb[0] & 0xF8) << 8) |
                              ((rgb[1] & 0xFC) << 3) | (rgb[2] >> 3);
    }
    if (!self.file.seek(0)) {
      self.file.close();
      return nullptr;
    }
    return &self;
  }

  static void closeFile(void* handle) {
    if (!handle) return;
    auto& self = *static_cast<MpadBootAnimation*>(handle);
    self.selectSd();
    self.file.close();
    digitalWrite(self.sdCs, HIGH);
  }

  static int32_t readFile(GIFFILE* source, uint8_t* buffer, int32_t count) {
    auto& self = *static_cast<MpadBootAnimation*>(source->fHandle);
    ++self.readRequests;
    if (count <= 0) return 0;
    if (self.expired() || self.ioError) {
      // Le decodeur doit aussi voir une fin de flux, sans reutiliser de donnees
      // anciennes dans son tampon lors d'une interruption en milieu d'image.
      memset(buffer, 0, count);
      source->iPos = source->iSize;
      return 0;
    }
    const int32_t remaining = source->iSize - source->iPos;
    if (count > remaining) count = remaining;
    if (count <= 0) return 0;
    // AnimatedGIF demande souvent 1 octet puis un petit bloc LZW. Les servir
    // depuis un cache evite autant d'appels SD, de mutex et de transactions SPI.
    int32_t read = 0;
    while (read < count) {
      const int32_t position = source->iPos + read;
      if (position < self.cacheStart || position >= self.cacheStart + self.cacheCount) {
        self.selectSd();
        if (self.file.position() != uint32_t(position) && !self.file.seek(position)) break;
        self.cacheStart = position;
        self.cacheCount = self.file.read(self.readCache, sizeof(self.readCache));
        ++self.sdRefills;
        if (self.cacheCount <= 0) break;
      }
      const int32_t offset = position - self.cacheStart;
      const int32_t available = self.cacheCount - offset;
      const int32_t amount = count - read < available ? count - read : available;
      memcpy(buffer + read, self.readCache + offset, amount);
      read += amount;
    }
    if (read < count) {
      self.ioError = true;
      memset(buffer + (read > 0 ? read : 0), 0, count - (read > 0 ? read : 0));
      source->iPos = source->iSize;
      return read > 0 ? read : 0;
    }
    source->iPos += read;
    return read;
  }

  static int32_t seekFile(GIFFILE* source, int32_t position) {
    auto& self = *static_cast<MpadBootAnimation*>(source->fHandle);
    if (position < 0 || position > source->iSize) {
      self.ioError = true;
      return -1;
    }
    // Deplacement logique : un seek dans le cache ne touche pas la carte.
    source->iPos = position;
    return source->iPos;
  }

  static void drawLine(GIFDRAW* draw) {
    auto& self = *static_cast<MpadBootAnimation*>(draw->pUser);
    if (self.expired() || self.drawError) return;
    // La restauration d'une image precedente (disposal 3) exige un framebuffer.
    if (draw->ucDisposalMethod > 2 || draw->iX < 0 || draw->iY < 0 ||
        draw->iWidth <= 0 || draw->iHeight <= 0 ||
        draw->iX + draw->iWidth > self.canvasWidth ||
        draw->iY + draw->iHeight > self.canvasHeight ||
        draw->y < 0 || draw->y >= draw->iHeight) {
      self.drawError = true;
      return;
    }
    self.selectDisplay();
    if (self.firstLine) {
      self.firstLine = false;
      // Appliquer le disposal de l'image precedente avant la nouvelle image.
      const bool firstFullFrame = self.previousW == 0 && draw->iX == 0 && draw->iY == 0 &&
                                  draw->iWidth == self.canvasWidth &&
                                  draw->iHeight == self.canvasHeight;
      self.restoreInLine = firstFullFrame || (self.previousDisposal == 2 &&
                           self.previousX == draw->iX && self.previousY == draw->iY &&
                           self.previousW == draw->iWidth && self.previousH == draw->iHeight);
      if (self.previousW == 0 && !firstFullFrame) self.display.fillScreen(self.canvasBackground);
      if (self.previousDisposal == 2 && !self.restoreInLine) {
        const int x = self.scaledX(self.previousX), y = self.scaledY(self.previousY);
        self.display.fillRect(x, y, self.scaledX(self.previousX + self.previousW) - x,
                              self.scaledY(self.previousY + self.previousH) - y,
                              self.previousBackground);
      }
      self.previousX = draw->iX;
      self.previousY = draw->iY;
      self.previousW = draw->iWidth;
      self.previousH = draw->iHeight;
      self.previousDisposal = draw->ucDisposalMethod;
      self.previousBackground = self.canvasBackground;
    }
    // Reduction au plus proche voisin, sans interpolation ni framebuffer.
    // Deux frontieres arrondies vers le haut couvrent aussi les images partielles.
    const int left = self.scaledX(draw->iX);
    const int right = self.scaledX(draw->iX + draw->iWidth);
    const int top = self.scaledY(draw->iY + draw->y);
    const int bottom = self.scaledY(draw->iY + draw->y + 1);
    if (bottom == top) {
      if ((draw->y & 15) == 15) vTaskDelay(1);
      return;
    }
    for (int x = left; x < right; ++x) {
      const int sourceX = self.sourceColumns[x] - draw->iX;
      const uint8_t pixel = draw->pPixels[sourceX];
      self.line[x] = self.restoreInLine && draw->ucHasTransparency &&
                     pixel == draw->ucTransparent ? self.canvasBackground : draw->pPalette[pixel];
    }
    // Cas du GIF fourni : bandes de 8 lignes, donc 60 transferts au lieu de
    // 480 par image. Aucun verrou SPI n'est conserve entre deux callbacks.
    if (left == 0 && right == width && (!draw->ucHasTransparency || self.restoreInLine)) {
      for (int y = top; y < bottom; ++y) self.queueLine(y);
      if ((draw->y & 15) == 15) vTaskDelay(1);
      return;
    }
    self.flushStrip();
    // Disposal 2 sur des rectangles identiques : fusionner le fond dans la ligne
    // plutot que transmettre un effacement plein ecran entre chaque image.
    int x = left;
    while (x < right && bottom > top) {
      while (x < right && !self.restoreInLine && draw->ucHasTransparency &&
             draw->pPixels[self.sourceColumns[x] - draw->iX] == draw->ucTransparent) ++x;
      const int start = x;
      while (x < right && (self.restoreInLine || !draw->ucHasTransparency ||
             draw->pPixels[self.sourceColumns[x] - draw->iX] != draw->ucTransparent)) {
        ++x;
      }
      if (x > start) {
        // Chaque appel termine sa transaction TFT avant la prochaine lecture SD.
        for (int y = top; y < bottom; ++y) {
          self.display.draw16bitRGBBitmap(start, y, self.line + start, x - start, 1);
        }
      }
    }
    // ESP32-C6 monocoeur : laisser tourner loop(), NimBLE et le watchdog.
    if ((draw->y & 15) == 15) vTaskDelay(1);
  }

  static void task(void* context) {
    auto& self = *static_cast<MpadBootAnimation*>(context);
    active() = &self;
    self.play();
    // Publication seulement une fois le fichier ferme et les deux CS relaches.
    active() = nullptr;
    self.done.store(true, std::memory_order_release);
    vTaskDelete(nullptr);
  }

  void play() {
    gif.begin(LITTLE_ENDIAN_PIXELS);
    const bool opened = gif.open("/animations/super_earth_boot.gif", openFile,
                                 closeFile, readFile, seekFile, drawLine);
    if (!opened || gif.getCanvasWidth() < width || gif.getCanvasWidth() > MAX_WIDTH ||
        gif.getCanvasHeight() < height || gif.getCanvasHeight() > 4096) {
      Serial.println("GIF : absent, invalide ou dimensions non prises en charge");
      closeFile(this); // open() peut echouer apres l'ouverture du fichier.
      return;
    }
    canvasWidth = gif.getCanvasWidth();
    canvasHeight = gif.getCanvasHeight();
    for (int x = 0; x < width; ++x) sourceColumns[x] = x * canvasWidth / width;
    GIFINFO info{};
    if (!gif.getInfo(&info) || ioError || info.iDuration <= 0) {
      Serial.println("GIF : duree source invalide");
      gif.close();
      return;
    }
    gif.reset();
    selectDisplay();
    display.fillScreen(canvasBackground);
    firstStarted = started = millis();
    timed = true;
    uint32_t nextFrame = 0;
    uint32_t sourceElapsed = 0, frames = 0, maxFrameMs = 0;
    uint32_t totalFrames = 0, maxAllFramesMs = 0;
    uint32_t cycle = 1;
    bool endOfFile = false;
    Serial.println("GIF : lecture de demarrage (8000 ms)");
    while (true) {
      // Apres les 8 premieres secondes, interrompre aussi un cycle en cours.
      // Le meme test dans les callbacks limite les transferts apres connexion.
      if (shouldStop()) break;
      if (expired()) {
        Serial.printf("GIF : cycle %lu termine, %lu images, image max %lu ms\n",
                      (unsigned long)cycle, (unsigned long)frames, (unsigned long)maxFrameMs);
        // Tant que le PC n'est pas connecte, reprendre un cycle de 8 secondes.
        // La tache n'est pas recreee et aucun framebuffer n'est alloue.
        gif.reset();
        started = millis();
        nextFrame = sourceElapsed = frames = maxFrameMs = 0;
        previousW = previousDisposal = 0;
        stripRows = 0;
        endOfFile = false;
        ++cycle;
        continue;
      }
      const uint32_t elapsed = millis() - started;
      if (!endOfFile && elapsed >= nextFrame) {
        firstLine = true;
        int frameDelay = 0;
        const uint32_t frameStarted = millis();
        const int result = gif.playFrame(false, &frameDelay, this);
        flushStrip();
        const uint32_t frameMs = millis() - frameStarted;
        if (frameMs > maxFrameMs) maxFrameMs = frameMs;
        if (frameMs > maxAllFramesMs) maxAllFramesMs = frameMs;
        if (!firstLine) { ++frames; ++totalFrames; }
        if (expired()) continue;
        if (drawError || ioError || result < 0 ||
            (result == 0 && gif.getLastError() != GIF_SUCCESS &&
             gif.getLastError() != GIF_EMPTY_FRAME)) {
          Serial.println("GIF : erreur de lecture ou format non pris en charge");
          break;
        }
        // Etirer les delais proportionnellement sur 8 s, sans erreur d'arrondi
        // cumulative : les neuf images sont espacees d'environ 889 ms.
        sourceElapsed += frameDelay > 0 ? uint32_t(frameDelay) : 10u;
        nextFrame = uint64_t(sourceElapsed) * durationMs / uint32_t(info.iDuration);
        endOfFile = result == 0;
      }
      vTaskDelay(1); // aucune attente active et aucun delay() dans loop().
    }
    gif.close();
    digitalWrite(lcdCs, HIGH);
    digitalWrite(sdCs, HIGH);
    Serial.printf("GIF : fin apres %lu ms, %lu images au total, image max %lu ms, %lu lectures / %lu acces SD\n",
                  (unsigned long)(millis() - firstStarted),
                  (unsigned long)totalFrames, (unsigned long)maxAllFramesMs,
                  (unsigned long)readRequests, (unsigned long)sdRefills);
  }
};

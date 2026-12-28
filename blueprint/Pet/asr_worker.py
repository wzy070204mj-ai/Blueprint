import sys, os, json, wave, array, re

def main():
    base = os.path.dirname(os.path.abspath(__file__))
    lib_dir = os.path.join(base, 'lib')
    if os.path.isdir(lib_dir) and lib_dir not in sys.path:
        sys.path.insert(0, lib_dir)

    import sherpa_onnx

    model_dir = os.path.join(base, 'sense-voice')
    model_path = os.path.join(model_dir, 'model.int8.onnx')
    tokens_path = os.path.join(model_dir, 'tokens.txt')
    if not os.path.isfile(model_path) or not os.path.isfile(tokens_path):
        print(json.dumps({"ok": False, "error": "missing sense-voice model"}, ensure_ascii=False), flush=True)
        return

    recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
        model=model_path,
        tokens=tokens_path,
        num_threads=4,
        use_itn=True,
        language='zh',
    )
    print("READY", flush=True)

    for raw_line in sys.stdin:
        path = raw_line.strip()
        if not path:
            continue
        if path == '__EXIT__':
            break
        try:
            with wave.open(path, 'rb') as wf:
                sr = wf.getframerate()
                frames = wf.readframes(wf.getnframes())
            pcm = array.array('h')
            pcm.frombytes(frames)
            samples = [x / 32768.0 for x in pcm]
            stream = recognizer.create_stream()
            stream.accept_waveform(sr, samples)
            recognizer.decode_stream(stream)
            text = re.sub(r'<\|[^|>]+\|>', '', stream.result.text or '').strip()
            print(json.dumps({"ok": True, "text": text}, ensure_ascii=False), flush=True)
        except Exception as ex:
            print(json.dumps({"ok": False, "error": str(ex)}, ensure_ascii=False), flush=True)

if __name__ == '__main__':
    main()
